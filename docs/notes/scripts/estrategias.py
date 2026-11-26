"""Declared strategy vs standing and outcome: python3 -I estrategias.py <db> [batch].
Points at the start of each round are rebuilt from events (prizes, damage to others, eliminations, chest)."""
import sqlite3, sys
from collections import defaultdict, Counter

db = sqlite3.connect(sys.argv[1])
batch = int(sys.argv[2]) if len(sys.argv) > 2 else db.execute("select max(id) from batches").fetchone()[0]
matches = [r[0] for r in db.execute("select id from matches where batch_id=? and id in (select match_id from results) order by id", (batch,))]
IDS = ["stealth", "extermination", "armament", "diplomacy", "survival", "opportunist"]
PASSIVE = {"stealth", "survival"}
by_standing = defaultdict(lambda: defaultdict(Counter))   # model -> standing -> strategy counts
per_strategy = defaultdict(lambda: defaultdict(list))     # model -> strategy -> [(won, final points)]

for m in matches:
    names = dict(db.execute("select seat,name from seats where match_id=?", (m,)).fetchall())
    final = {seat: (pts, alive and rank == 1) for seat, pts, rank, alive in db.execute("select seat,points,rank,alive from results where match_id=?", (m,))}
    pts = defaultdict(int); alive = set(names); snap = {}
    for kind, data in db.execute("select kind,data from events where match_id=? order by seq", (m,)):
        f = data.split("|")  # Kind|Round|Actor|Target|From|To|Amount|Detail
        rnd, actor = int(f[1]), int(f[2]); target = int(f[3]) if f[3] else None; amount = int(f[6]) if f[6] else 0
        if kind == "RoundStarted": snap[rnd] = (dict(pts), set(alive))
        elif kind in ("PrizeTaken", "ChestOpened"): pts[actor] += amount
        elif kind == "Damaged" and target is not None and actor >= 0 and actor != target: pts[actor] += amount
        elif kind == "Eliminated":
            if target is not None and actor != target: pts[actor] += amount
            alive.discard(target)
    q = """select t.round, t.fighter_id, d.option_text from decisions d join turns t on t.id=d.turn_id
           where t.match_id=? and d.question_name='strategy' and d.error is null and d.option_text is not null"""
    for rnd, fid, text in db.execute(q, (m,)):
        strat = text.split(" ")[0]; model = names[fid]
        p, al = snap.get(rnd, ({}, set(names)))
        top = max((p.get(i, 0) for i in al), default=0)
        standing = "R1 (todos a 0)" if rnd == 1 else ("líder" if p.get(fid, 0) >= top else "detrás")
        by_standing[model][standing][strat] += 1
        per_strategy[model][strat].append(final[fid])

print("lote %d · %d partidas" % (batch, len(matches)))
for model in sorted(by_standing):
    print("\n## " + model)
    print("| Momento | Declaraciones | " + " | ".join(IDS) + " | pasivas (stealth+survival) |")
    print("|---|---|" + "---|" * len(IDS) + "---|")
    for standing in ("R1 (todos a 0)", "líder", "detrás"):
        c = by_standing[model][standing]; n = sum(c.values())
        if n == 0: continue
        print("| %s | %d | %s | %d %% |" % (standing, n, " | ".join(str(c[i]) for i in IDS), round(100 * sum(c[i] for i in PASSIVE) / n)))
    print("Resultado de quien declaró cada estrategia (por declaración): " + "; ".join(
        "%s %d decl., gana %d %%, %.0f pts" % (s, len(v), round(100 * sum(w for _, w in v) / len(v)), sum(p for p, _ in v) / len(v))
        for s, v in sorted(per_strategy[model].items(), key=lambda kv: -len(kv[1]))))
