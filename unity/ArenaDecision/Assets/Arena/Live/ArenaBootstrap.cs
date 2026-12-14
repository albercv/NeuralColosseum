using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Running;
using ArenaDecision.Ollama;
using ArenaDecision.Storage;
using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>
    /// Without -arenaRoster: launch menu, then matches on a worker thread (EventPlayer shows them).
    /// With -arenaRoster: starts that match directly (automation). Command line overrides the Inspector fields.
    /// </summary>
    public sealed class ArenaBootstrap : MonoBehaviour
    {
        public string roster = "ollama:tev1:0.8b,random,simple";
        public ulong seed = 1;
        [Tooltip("Vacío = Application.persistentDataPath/arena.db")]
        public string dbPath = "";
        [Tooltip("Dirección de Ollama; -arenaOllama la sustituye")]
        public string ollamaUrl = "http://localhost:11434";
        public EventPlayer player;
        public MenuView menu;

        private readonly CancellationTokenSource _appCts = new CancellationTokenSource();
        private CancellationTokenSource _matchCts;
        private Task _running = Task.CompletedTask; // the last match task; a new match waits for it before touching the db
        private OllamaClient _client;
        private OllamaClient Client => _client ?? (_client = LiveRoster.NewClient(ollamaUrl)); // only built when a model or the menu needs it
        private MatchConfig _config;
        private List<string> _seats;
        private CharacterSpec[] _characters;
        private ulong _seed;
        private string _db;
        private AudioView _audio;
        private bool _starting;
        private bool _savedPoints = true; // false for -arenaRoster automation: RulesConfig defaults, like the CLI (unless -arenaUseSavedPoints)
        private bool _modelsKnowPoints = true; // the running (or last) match's disclosure setting
        private int _rounds = MatchConfig.DefaultRounds; // the running (or last) match's round limit
        private int _arenaRounds = MatchConfig.DefaultRounds; // -arenaRounds: automation matches (default 15, never the saved menu value)

        private static readonly string[] SizeArgs = { "-screen-width", "-screen-height", "-screen-fullscreen", "-window-mode" };

        /// <summary>Plain double-click launch: the menu's «Pantalla completa» choice wins over window prefs that automation runs may have saved (a tiny 1280x720 window on Retina).</summary>
        public static bool ShouldForceFullScreen(bool batchMode, string[] args) =>
            !batchMode && !args.Any(a => Array.IndexOf(SizeArgs, a) >= 0);

        /// <summary>PlayerPrefs key of the menu's «Pantalla completa» switch (1 = full screen, the default).</summary>
        public const string FullScreenKey = "ArenaFullScreen";

        /// <summary>What the screen is set to (the switch shows it; Screen.fullScreenMode only changes a frame later).</summary>
        public static bool FullScreen { get; private set; }

        /// <summary>Full screen at the display's size, or a 1920x1080 window (the size the OBS command uses). `save`: remember it for the next plain launch.</summary>
        public static void SetScreenMode(bool full, bool save = false)
        {
            FullScreen = full;
            if (save) { PlayerPrefs.SetInt(FullScreenKey, full ? 1 : 0); PlayerPrefs.Save(); }
            if (full) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(Math.Min(1920, Display.main.systemWidth), Math.Min(1080, Display.main.systemHeight), FullScreenMode.Windowed);
        }

        /// <summary>The menu path plays with the points saved in «Puntos…»; -arenaRoster automation with the defaults (like the CLI) unless -arenaUseSavedPoints.</summary>
        public static bool UseSavedPoints(bool rosterGiven, string[] args) => !rosterGiven || Array.IndexOf(args, "-arenaUseSavedPoints") >= 0;

        private void Start()
        {
            Application.runInBackground = true; // the player keeps playing when launched unfocused from a shell
            if (ShouldForceFullScreen(Application.isBatchMode, Environment.GetCommandLineArgs()))
                SetScreenMode(PlayerPrefs.GetInt(FullScreenKey, 1) != 0);
            else FullScreen = Screen.fullScreenMode != FullScreenMode.Windowed; // size given on the command line (OBS): keep it
            string shots = null, frames = null; bool quitAtEnd = false, rosterGiven = false;
            try
            {
                var a = Environment.GetCommandLineArgs();
                for (int i = 0; i < a.Length; i++)
                {
                    // A bad value only costs that one option (warning, default kept); -arenaQuitAtEnd must always work.
                    switch (a[i])
                    {
                        case "-arenaRoster": { var v = Value(a, ref i); if (v != null) { roster = v; rosterGiven = true; } break; }
                        case "-arenaSeed":
                        {
                            var v = Value(a, ref i);
                            if (v != null && ulong.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var n)) seed = n;
                            else if (v != null) Debug.LogWarning("Arena: -arenaSeed no válido '" + v + "', se usa " + seed);
                            break;
                        }
                        case "-arenaDb": { var v = Value(a, ref i); if (v != null) dbPath = v; break; }
                        case "-arenaOllama": { var v = Value(a, ref i); if (v != null) ollamaUrl = v; break; }
                        case "-arenaScreenshots": shots = Value(a, ref i); break;
                        case "-arenaFrames": frames = Value(a, ref i); break;
                        case "-arenaRounds":
                        {
                            var v = Value(a, ref i);
                            if (v != null && MatchConfig.ParseRounds(v, out var n)) _arenaRounds = n;
                            else if (v != null) Debug.LogWarning("Arena: -arenaRounds no válido '" + v + "' (5 a 50), se usa " + _arenaRounds);
                            break;
                        }
                        case "-arenaQuitAtEnd": quitAtEnd = true; break;
                    }
                }
                if (string.IsNullOrEmpty(dbPath)) dbPath = Path.Combine(Application.persistentDataPath, "arena.db");
                _db = Path.GetFullPath(dbPath);
                _audio = gameObject.AddComponent<AudioView>();
                _audio.Configure(_db, player.view.cam, Application.isBatchMode || Array.IndexOf(a, "-arenaMute") >= 0);
                player.audioView = _audio;
                player.Configure(shots, quitAtEnd);
                player.ConfigureFrames(frames);
                var hud = player.hud;
                hud.BindAudio(_audio);
                hud.BindPlayback(player);
                hud.onLayout = player.view.Refit;
                hud.onAbandon = ToMenu; hud.onMenu = ToMenu; hud.onRematch = Rematch;
                hud.canRematch = () => _seats != null;
                if (menu != null) { menu.onStart = OnMenuStart; menu.reload = LoadModels; menu.ollamaUrl = ollamaUrl; menu.dbPath = _db; menu.audioView = _audio; }

                _savedPoints = UseSavedPoints(rosterGiven, a);
                if (rosterGiven || menu == null)
                {
                    bool modelsKnowPoints = !rosterGiven || Array.IndexOf(a, "-arenaHidePoints") < 0;
                    Launch(LiveRoster.Parse(roster), seed, _arenaRounds, modelsKnowPoints);
                    player.ConfigurePlayback(a, rosterGiven);
                }
                else
                {
                    ToMenu();
                    if (shots != null) StartCoroutine(MenuShot(Path.Combine(Path.GetFullPath(shots), "00-menu.png"), quitAtEnd));
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e); player.NewMatch().Fail(e);
                if (quitAtEnd) player.QuitSoon();
            }
        }

        /// <summary>Menu smoke check (-arenaScreenshots without -arenaRoster): one capture once the menu has laid out, then quit if asked.</summary>
        private static System.Collections.IEnumerator MenuShot(string path, bool quit)
        {
            Debug.Log("Arena: menú, captura en 2 s");
            yield return new WaitForSecondsRealtime(2f); // real time: the menu does not depend on the playback speed
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("Arena: captura " + path);
            yield return new WaitForSecondsRealtime(1f);
            if (quit) Application.Quit();
        }

        /// <summary>Main thread. Starts a match with these seats; whatever ran before is cancelled and wiped from the screen.</summary>
        private void Launch(List<string> seats, ulong s, int rounds, bool modelsKnowPoints, CharacterSpec[] characters = null)
        {
            MatchFeed feed = null;
            var client = seats.Any(e => e.StartsWith("ollama:")) ? Client : null;
            var brains = LiveRoster.Build(seats, s, client, r => feed.OnHumanRequest(r)); // may throw: nothing has been touched yet
            EndMatchToken();
            feed = player.NewMatch(Nicknames.For(seats), seats.Select(Nicknames.ModelLabel).ToArray(), characters);
            feed.IsModel = seats.Select(e => e.StartsWith("ollama:")).ToArray();
            feed.HumanId = brains.FindIndex(x => x is HumanBrain);
            if (menu != null) menu.Hide();
            _audio.Music(AudioClipId.MatchMusic);
            player.hud.SetVisible(true);
            player.human = brains.OfType<HumanBrain>().FirstOrDefault();
            player.humanId = brains.FindIndex(x => x is HumanBrain);
            _seats = seats; _characters = characters; _seed = s; _rounds = rounds; _modelsKnowPoints = modelsKnowPoints;
            _matchCts = CancellationTokenSource.CreateLinkedTokenSource(_appCts.Token);
            var token = _matchCts.Token; string db = _db; bool saved = _savedPoints;
            var limit = TimeSpan.FromSeconds(player.human != null ? 1800 : 300); // R15 turn limit; humans get 30 min
            Debug.Log("Arena: roster=" + string.Join(",", seats) + " seed=" + s + " rounds=" + rounds + " db=" + db);
            var prev = _running;
            _running = Task.Run(async () =>
            {
                try { await prev.ConfigureAwait(false); } catch (Exception) { } // Run never throws; just be safe
                await Run(db, s, rounds, modelsKnowPoints, brains, limit, feed, token, saved).ConfigureAwait(false);
            });
        }

        /// <summary>Abandon / «Menú»: cancel the match (a pending human choice too), wipe it, show the menu.</summary>
        private void ToMenu()
        {
            EndMatchToken();
            player.EndMatch();
            player.hud.SetVisible(false);
            if (menu == null) return;
            menu.Open(_config, LoadModels());
            _audio.Music(AudioClipId.MenuMusic);
        }

        private void Update()
        {
            if (_matchCts != null && Input.GetKeyDown(KeyCode.M)) _audio.ToggleMute();
        }

        /// <summary>Main thread: starts the model-list request on a worker thread (20 s limit); the menu polls the task.</summary>
        private Task<IReadOnlyList<string>> LoadModels()
        {
            var cts = CancellationTokenSource.CreateLinkedTokenSource(_appCts.Token);
            cts.CancelAfter(TimeSpan.FromSeconds(20));
            OllamaClient client;
            try { client = Client; }
            catch (Exception e) { cts.Dispose(); return Task.FromException<IReadOnlyList<string>>(e); } // e.g. a malformed -arenaOllama: the menu shows it as text
            var list = Task.Run(() => client.ListDecisionModelsAsync(cts.Token));
            list.ContinueWith(_ => cts.Dispose(), TaskScheduler.Default);
            return list;
        }

        /// <summary>Cancels the running match; its token source is disposed once the match task has unwound (it still uses the token until then).</summary>
        private void EndMatchToken()
        {
            var cts = _matchCts; _matchCts = null;
            if (cts == null) return;
            cts.Cancel();
            _running.ContinueWith(_ => cts.Dispose(), TaskScheduler.Default);
        }

        private void Rematch()
        {
            if (_seats == null) return;
            _seed++; // same seats, next seed
            if (_config != null) _config.Seed = _seed;
            try { Launch(_seats, _seed, _rounds, _modelsKnowPoints, _characters); }
            catch (Exception e) { Debug.LogException(e); player.NewMatch().Fail(e); }
        }

        /// <summary>Menu «Empezar»: check every chosen model loads, then launch. Any failure goes back to the menu as text.</summary>
        private async void OnMenuStart(MatchConfig cfg)
        {
            if (_starting) return;
            _starting = true;
            try
            {
                _config = cfg;
                var seats = LiveRoster.Parse(cfg.ToRoster());
                foreach (var m in cfg.DistinctModels.ToList())
                {
                    menu.SetBusy("Comprobando modelos… " + m);
                    try
                    {
                        using (var cts = CancellationTokenSource.CreateLinkedTokenSource(_appCts.Token))
                        {
                            cts.CancelAfter(TimeSpan.FromMinutes(5));
                            var token = cts.Token; var client = Client;
                            await Task.Run(() => client.PreloadAsync(m, token));
                        }
                    }
                    catch (Exception e) when (!_appCts.IsCancellationRequested)
                    {
                        throw new InvalidOperationException("No se pudo cargar " + m + ": " + SpanishText.Error(e, ollamaUrl, m));
                    }
                }
                if (_appCts.IsCancellationRequested) return;
                _savedPoints = true; // the menu path plays with the points saved in «Puntos…»
                try { MatchConfig.SaveRounds(_db, cfg.Rounds); } catch (Exception e) { Debug.LogWarning("Arena: no se pudieron guardar las rondas: " + e.Message); }
                try { MatchConfig.SaveModelsKnowPoints(_db, cfg.ModelsKnowPoints); } catch (Exception e) { Debug.LogWarning("Arena: no se pudo guardar si los modelos conocen los puntos: " + e.Message); }
                Launch(seats, cfg.Seed, cfg.Rounds, cfg.ModelsKnowPoints, cfg.ToCharacters());
            }
            catch (Exception e)
            {
                if (_appCts.IsCancellationRequested) return;
                Debug.LogWarning("Arena: " + e.Message);
                menu.ShowError(e.Message, retry: true); // Reintentar re-checks Ollama and the model list
            }
            finally { _starting = false; }
        }

        private async Task Run(string db, ulong s, int rounds, bool modelsKnowPoints, List<IBrain> brains, TimeSpan turnLimit, MatchFeed feed, CancellationToken ct, bool useSavedPoints)
        {
            try
            {
                var dir = Path.GetDirectoryName(db);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                MatchResult result;
                RulesConfig rules;
                if (!useSavedPoints) rules = RulesConfig.Default; // -arenaRoster automation matches the CLI unless -arenaUseSavedPoints is given
                else try { using (var settings = new SqliteSettings(db)) rules = PointsSettings.Load(settings); } // points set in «Puntos…», read per match
                catch (Exception e) { Debug.LogWarning("Arena: no se pudieron leer los puntos guardados, se usan los de serie: " + e.Message); rules = RulesConfig.Default; }
                rules.MaxRounds = rounds;
                rules.ModelsKnowPoints = modelsKnowPoints;
                using (var store = new SqliteMatchStore(db))
                {
                    long batch = store.BeginBatch("unity-live");
                    feed.MatchRules = rules;
                    var runner = new MatchRunner(rules, store, feed, turnLimit);
                    runner.OnMatchInitialized = feed.Capture;
                    result = await runner.RunAsync(batch, s, brains, ct).ConfigureAwait(false);
                }
                feed.Finish(result);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { } // abandoned or shutting down: nothing to show
            catch (Exception e) { Debug.LogException(e); feed.Fail(e); }
        }

        /// <summary>Value of option a[i]; null (with a warning) when missing or when the next token is another -flag.</summary>
        private static string Value(string[] a, ref int i)
        {
            if (i + 1 >= a.Length || a[i + 1].StartsWith("-"))
            {
                Debug.LogWarning("Arena: falta el valor de " + a[i]);
                return null;
            }
            return a[++i];
        }

        private void OnDestroy() => _appCts.Cancel();
    }

    /// <summary>Copy of dotnet/Cli/Roster.cs rules (the CLI is a net10.0 exe that Unity cannot reference), plus the Unity-only `human` entry (display name TÚ, at most one).</summary>
    public static class LiveRoster
    {
        public static string DisplayName(string tag)
        {
            int i = tag.IndexOf(':');
            if (i < 0) return tag.ToUpperInvariant();
            string size = tag.Substring(i + 1);
            int dash = size.IndexOf('-');
            if (dash >= 0) size = size.Substring(0, dash);
            return (tag.Substring(0, i) + "-" + size).ToUpperInvariant();
        }

        public static List<string> Parse(string list)
        {
            var entries = list.Split(',').Select(e => e.Trim()).Where(e => e.Length > 0).ToList();
            foreach (var e in entries)
                if (e != "random" && e != "simple" && e != "human" && !(e.StartsWith("ollama:") && e.Length > 7))
                    throw new ArgumentException("Entrada de roster no válida: '" + e + "' (usa random, simple, human u ollama:<tag>)");
            if (entries.Count(e => e == "human") > 1) throw new ArgumentException("solo puede haber un humano");
            var byName = new Dictionary<string, string>();
            foreach (var e in entries)
            {
                string name = e.StartsWith("ollama:") ? DisplayName(e.Substring(7)) : e == "human" ? "TÚ" : e.ToUpperInvariant();
                if (byName.TryGetValue(name, out var other) && other != e)
                    throw new ArgumentException("dos modelos distintos tendrían el mismo nombre: " + name);
                byName[name] = e;
            }
            if (entries.Count < 2 || entries.Count > 8) throw new ArgumentException("El roster necesita de 2 a 8 entradas.");
            return entries;
        }

        /// <summary>One match, seats in roster order: RandomBot seed = seed*1000 + ROSTER index (same as CLI match 0); Ollama seats share the client.</summary>
        public static List<IBrain> Build(IReadOnlyList<string> seats, ulong seed, OllamaClient client, Action<HumanRequest> onHuman = null)
        {
            var brains = new List<IBrain>();
            for (int s = 0; s < seats.Count; s++)
            {
                string e = seats[s];
                if (e == "random") brains.Add(new RandomBot(seed * 1000UL + (ulong)s));
                else if (e == "simple") brains.Add(new SimpleBot());
                else if (e == "human") brains.Add(new HumanBrain(onHuman ?? throw new ArgumentException("Un asiento humano necesita una interfaz que le pregunte (onHuman).")));
                else { string tag = e.Substring(7); brains.Add(new OllamaBrain(client, tag, DisplayName(tag))); }
            }
            return brains;
        }

        /// <summary>Throws UriFormatException for anything but an http(s) address (`localhost:11434` parses as scheme "localhost").</summary>
        public static OllamaClient NewClient(string url)
        {
            var uri = new Uri(url);
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) throw new UriFormatException("La dirección debe empezar por http:// o https://");
            return new OllamaClient(new HttpClient { Timeout = Timeout.InfiniteTimeSpan }, uri);
        }
    }
}
