"""Per-model summary of a model-only batch: python3 -I medir.py <db> [batch]."""
import sqlite3, sys, re
from collections import defaultdict

db = sqlite3.connect(sys.argv[1])
batch = int(sys.argv[2]) if len(sys.argv) > 2 else db.execute("select max(id) from batches").fetchone()[0]
matches = [r[0] for r in db.execute("select id from matches where batch_id=? order by id", (batch,))]
S = defaultdict(lambda: defaultdict(int))
chest_lines = []

for m in matches:
    names = dict(db.execute("select seat,name from seats where match_id=?", (m,)).fetchall())
    for seat, name, points, rank, alive in db.execute("select seat,name,points,rank,alive from results where match_id=?", (m,)):
        s = S[name]; s["matches"] += 1; s["points"] += points; s["alive"] += alive; s["wins"] += 1 if (alive and rank == 1) else 0
    chest = {}
    for kind, data in db.execute("select kind,data from events where match_id=? order by seq", (m,)):
        f = data.split("|")  # Kind|Round|Actor|Target|From|To|Amount|Detail
        rnd, actor = int(f[1]), int(f[2])
        target = int(f[3]) if f[3] else None
        if kind == "PrizeTaken": S[names[actor]]["prizes"] += 1
        elif kind == "TrapTriggered": S[names[actor]]["traps"] += 1
        elif kind == "Eliminated" and target is not None and actor != target: S[names[actor]]["kills"] += 1
        elif kind == "ChestSpawned": chest["spawn"] = "R%d %s (%s)" % (rnd, f[5], f[7])
        elif kind == "KeyTaken": chest.setdefault("keys", []).append("R%d %s" % (rnd, names[actor])); S[names[actor]]["keys"] += 1
        elif kind == "KeyDropped": chest.setdefault("drops", []).append("R%d" % rnd)
        elif kind == "ChestOpened": chest["opened"] = "R%d %s" % (rnd, names[actor]); S[names[actor]]["opened"] += 1
    chest_lines.append("partida %d: cofre %s · llave %s · abierto %s" % (
        m, chest.get("spawn", "no aparece"), ", ".join(chest.get("keys", [])) or "nadie",
        chest.get("opened", "no")))
    q = """select t.fighter_id, d.option_text, d.question_name from decisions d join turns t on t.id=d.turn_id
           where t.match_id=? and d.error is null"""
    for fid, text, qn in db.execute(q, (m,)):
        s = S[names[fid]]
        if qn != "action" or text is None: continue
        s["decisions"] += 1
        if text.startswith("End turn"): s["endturn"] += 1
        if text.startswith("Open chest"): s["open_opt"] += 1
        if not text.startswith("Move "): continue
        s["moves"] += 1
        hints = text.split(" - ", 1)[1] if " - " in text else ""
        first = hints.split(";")[0]
        if first.startswith("closer to") and not re.match(r"closer to (crystal|potion|energy|the key|the chest)", first): s["to_rival"] += 1
        if re.search(r"closer to (crystal|potion|energy)", hints): s["to_prize"] += 1
        if re.search(r"(closer to|away from) the (key|chest)", hints):
            s["chest_moves"] += 1
            if re.search(r"closer to the (key|chest)", hints): s["to_chest"] += 1

pct = lambda a, b: "—" if b == 0 else "%d %%" % round(100 * a / b)
print("lote %d · %d partidas" % (batch, len(matches)))
print("| Modelo | Pts medios | Victorias | Vivo al final | Premios/partida | Trampas | Elim. | Hacia rival | Hacia premio | Hacia llave/cofre* | Llaves | Cofres | Terminar turno / decisiones |")
print("|---|---|---|---|---|---|---|---|---|---|---|---|---|")
for name, s in sorted(S.items()):
    n = s["matches"]
    print("| %s | %.0f | %d | %d/%d | %.2f | %d | %d | %s | %s | %s | %d | %d | %d / %d |" % (
        name, s["points"] / n, s["wins"], s["alive"], n, s["prizes"] / n, s["traps"], s["kills"],
        pct(s["to_rival"], s["moves"]), pct(s["to_prize"], s["moves"]), pct(s["to_chest"], s["chest_moves"]),
        s["keys"], s["opened"], s["endturn"], s["decisions"]))
print("* de los movimientos con pista de llave/cofre (después de aparecer el cofre)")
for l in chest_lines: print(l)
