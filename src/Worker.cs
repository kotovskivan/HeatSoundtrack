// Рабочий процесс: "Heat Soundtrack.exe --worker job.json". Пишет в stdout строки для окна:
//   STEP <ключ> [текст]   — шаг (ключ переводится в окне)
//   PCT <0..100>          — прогресс шага
//   ERR <ключ> [текст]    — ошибка, понятная человеку
//   OK <json>             — готово
// Задачи: extract — список треков игры по контекстам и фоны из игры игрока (в zip нет файлов EA); build — собрать мод.
//
// Музыка NFS Heat (разбор 13.11.2026, igry/nfs-heat/README.md; тест в игре — tools/heat-reader testmod, «работает»):
//   песня = NewWaveAsset (EBX, 1 чанк звука EA Layer3) + NewWaveResource (RES — SBle как в Unbound, ключ = djb2 от GUID корня);
//   контексты = списки Playables во фразах (MusicPhraseData) музыкальных ассетов: гараж Play_Garage (фразы P_<песня> -> сегмент),
//   город Day / Night и гонка PlayGenericRace (сегменты MusicSegmentData прямо в списке). Своя песня = НОВЫЙ ассет звука + новые
//   сегмент (+ фраза в гараже) и MusicMetadata — дописываются в список: треки игры остаются (не замена). Выключить трек игры — убрать из списка.
//   Старт гонки (v2, 17.11, тест в игре — outputs/nfs-heat/test-start): PlayRaceIntro → свое вступление из 6 кусков у песни с меткой GO
//   (Intros / NewIntro ниже, звук — Audio.IntroPieces); вступления игры — только у включенных треков игры. Окна для GO в Heat пока нет.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using FrostySdk;
using FrostySdk.Ebx;
using FrostySdk.IO;
using FrostySdk.Interfaces;
using FrostySdk.Managers;
using FrostySdk.Managers.Entries;
using FrostySdk.Resources;

class WLog : ILogger
{
    int lastPct = -1;
    public void Log(string t, params object[] v)
    {
        string s = Fmt(t, v);
        if (s.StartsWith("progress:"))
        {
            double d; if (double.TryParse(s.Substring(9).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d))
            { int p = (int)d; if (p != lastPct) { lastPct = p; Worker.Say("PCT " + p); } }
            return;
        }
        App.Log("frosty: " + s);
    }
    public void LogWarning(string t, params object[] v) { App.Log("frosty WARN " + Fmt(t, v)); }
    public void LogError(string t, params object[] v) { App.Log("frosty ERR " + Fmt(t, v)); }
    static string Fmt(string t, object[] v) { try { return v == null || v.Length == 0 ? t : string.Format(t, v); } catch { return t; } }
}

static class Worker
{
    const string GARAGE = "audio/music/roboto/roboto_licensedmusic_garage";
    const string FREEDRIVE = "audio/music/roboto/roboto_music_freedrive";
    const string RACEDAY = "audio/music/roboto/roboto_licensedmusic_raceday";
    const string RACENIGHT = "audio/music/roboto/roboto_licensedmusic_racenight";
    // образец ассета звука — песня города: ее бандлы (gamelogic/music + robotoprogression) покрывают все контексты (у гаража / гонки — только gamelogic/music)
    const string WAVE_TPL = "audio/music/roboto/playlist/dc_inna_tumanera";
    const string GA_OUTRO = "VirtualSpace_Outro";   // список переходных фраз гаража (FollowOnPlayable) — туда и наши P_VS_
    const string GA_PHR = "P_Tycho_Easy";   // образец фразы гаража (сегмент + 2 MusicMetadata + FollowOnPlayable -> петля гаража) — проверено в игре 13.11
    // старт гонки (v2, 17.11): список вступлений и образцы фраз (6 сегментов: Pane_01-04, Countdown, Race) — у конкурента эти два проверены в игре
    const string INTRO_LIST = "PlayRaceIntro", INTRO_GEN = "PlayGenericRace";
    static readonly Dictionary<string, string> INTRO_TPL = new Dictionary<string, string> {
        { "raceDay", "DI_Intro_TOG_TurningUpForTheSunshine" }, { "raceNight", "NI_Intro_MNKYBSNSS_OtroLugar" } };
    const uint SEG_LEN = 0x6CFCCE5B, CHK_SIZE = 0xDC19107B, CHK_GUID = 0xF4369173;   // поля SBle (как в Unbound, Sble.cs)
    const uint WAVE_ID = 0xF5F914D9;   // Id звука (в DS_SEL и DS_VAR) — у каждой песни свой (баг 14.11: у всех 20 был Id образца)
    static readonly HashSet<ulong> waveIds = new HashSet<ulong>();
    // контексты своей песни: ключ = Song.Ctx, ассет музыки, фраза-список; Phrase — в списке фразы (гараж), иначе сегменты
    class CtxDef { public string Key, Asset, List; public bool Phrase; }
    static readonly CtxDef[] CTX = {
        new CtxDef { Key = "garage", Asset = GARAGE, List = "Play_Garage", Phrase = true },
        new CtxDef { Key = "cityDay", Asset = FREEDRIVE, List = "Day" },
        new CtxDef { Key = "cityNight", Asset = FREEDRIVE, List = "Night" },
        new CtxDef { Key = "raceDay", Asset = RACEDAY, List = "PlayGenericRace" },
        new CtxDef { Key = "raceNight", Asset = RACENIGHT, List = "PlayGenericRace" } };

    // фоны окна: имя в игре -> файл (не BC7 / нет в игре — пропускается, окно живет без него)
    static readonly string[][] BG = {
        new[] { "ui/textures/bootflow/loadingscreen4k", "photo.jpg", "1920" },
        new[] { "ui/textures/onboarding/onboard_background", "leak.jpg", "1920" },
        new[] { "ui/textures/common/nfs_simple_logo", "logo.png", "0" } };

    static AssetManager am;
    static Dictionary<string, object> job;

    public static void Say(string s) { Console.WriteLine(s); Console.Out.Flush(); App.Log("worker> " + s); }
    // прогресс по песням (счетчик + полоса в окне) — только окну, без log.txt (иначе +сотни строк на сборку)
    static void Tell(string step, int done, int all, bool log = false) { if (log) App.Log("worker> STEP " + step); Console.WriteLine("STEP " + step); Console.WriteLine("PCT " + (100 * done / Math.Max(1, all))); Console.Out.Flush(); }

    public static int Run(string jobPath)
    {
        try { Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true }); } catch { }
        try
        {
            job = App.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(jobPath, Encoding.UTF8));
            string task = (string)job["task"];
            var mx = new System.Threading.Mutex(false, MutexName);
            bool got; try { got = mx.WaitOne(0); } catch (System.Threading.AbandonedMutexException) { got = true; }   // прошлый упал — мьютекс наш
            if (!got) { mx.Dispose(); throw new UserError("busyOld"); }
            busyMutex = mx;
            object par; if (job.TryGetValue("parent", out par) && par != null) WatchParent(Convert.ToInt32(par));
            App.Log("worker start: " + task);
            if (task == "extract") Extract();
            else if (task == "build") Build();
            else throw new Exception("unknown task " + task);
            return 0;
        }
        catch (UserError e) { App.Log("worker user error: " + e); Say("ERR " + e.Key + (e.Arg != null ? " " + e.Arg.Replace("\n", " ") : "")); return 2; }
        catch (Exception e)
        {
            App.Log("worker crash: " + e);
            // P2-01: нет Visual C++ (FrostyHash.dll / libzstd / zlibwapi не грузятся; Oodle игры не загрузился — Frosty падает NullReference
            // в DecompressOodle) — окно предложит установщик из app\vcredist
            for (var x = e; x != null; x = x.InnerException)
                if ((x is FileNotFoundException && x.Message.Contains("FrostyHash") && File.Exists(Path.Combine(App.FrostyDir, "FrostyHash.dll")))
                    || (x is DllNotFoundException && (x.Message.Contains("zstd") || x.Message.Contains("zlib")))
                    || (x is NullReferenceException && (x.StackTrace ?? "").Contains("Oodle")))
                { Say("ERR vcMissing " + x.GetType().Name); return 1; }
            Say("ERR crash " + e.GetType().Name + ": " + e.Message.Replace("\n", " ")); return 1;
        }
        finally { if (busyMutex != null) try { busyMutex.ReleaseMutex(); } catch { } }
    }

    // программа закрылась / ее убили — выходим и мы (и гасим кодировщик Tool.exe). Мод в Mods цел: новый подменяет старый в самом конце (.part)
    static void WatchParent(int pid)
    {
        System.Diagnostics.Process parent;
        try { parent = System.Diagnostics.Process.GetProcessById(pid); } catch { App.Log("worker: program already closed - stopping"); Environment.Exit(3); return; }
        new System.Threading.Thread(() =>
        {
            try { parent.WaitForExit(); } catch { return; }
            App.Log("worker: program closed - stopping");
            try { var c = Audio.Current; if (c != null && !c.HasExited) c.Kill(); } catch { }
            Environment.Exit(3);
        }) { IsBackground = true }.Start();
    }

    // рабочий процесс от прошлого запуска еще жив — новая программа не запускает второй поверх
    public static string MutexName { get { return "HeatSoundtrack-worker-" + (App.Root.ToLowerInvariant().GetHashCode() & 0x7fffffff); } }
    static System.Threading.Mutex busyMutex;

    // ---------- загрузка игры через Frosty ----------
    static void Load()
    {
        string game = (string)job["game"], fmm = (string)job["fmm"];
        if (!Find.IsGame(game)) throw new UserError("noGame");
        if (!Find.IsFmm(fmm)) throw new UserError("noFmm");
        string keyPath = Find.KeyPath(fmm);
        if (!File.Exists(keyPath)) throw new UserError("noKey", fmm);
        Directory.SetCurrentDirectory(App.FrostyDir);
        string caches = Path.Combine(App.FrostyDir, "Caches"); Directory.CreateDirectory(caches);
        string myCache = Path.Combine(caches, "NFSHEAT.cache"), fmmCache = Path.Combine(fmm, "Caches", "NFSHEAT.cache");
        bool fresh = false;
        if (!File.Exists(myCache) && File.Exists(fmmCache))
        {
            Say("STEP copyCache");
            try { File.Copy(fmmCache, myCache + ".tmp", true); File.Move(myCache + ".tmp", myCache); } catch (Exception e) { App.Log("copy cache: " + e.Message); }
        }
        if (!File.Exists(myCache)) fresh = true;
        Say(fresh ? "STEP firstLoad" : "STEP loadGame");

        File.WriteAllText(Path.Combine(App.FrostyDir, "config.json"),
            App.Json.Serialize(new Dictionary<string, object> {
                { "Games", new Dictionary<string, object> { { App.Profile, new Dictionary<string, object> { { "GamePath", game }, { "Options", new Dictionary<string, object>() }, { "Packs", new Dictionary<string, object>() } } } } },
                { "GlobalOptions", new Dictionary<string, object>() } }), new UTF8Encoding(false));

        var lg = new WLog();
        ProfilesLibrary.Initialize(new List<Profile>());
        if (!ProfilesLibrary.SelectProfile(App.Profile)) throw new Exception("profile " + App.Profile + " not selected");
        // ключ Heat составной (16 416 Б = Key1 16 + Key2 16 + Key3 16384, ключ с Nexus 74); 16 Б — один ключ на все три
        byte[] raw = File.ReadAllBytes(keyPath);
        if (raw.Length < 16) throw new UserError("badKey", keyPath);   // 24.11 (из песочницы Unbound 1.0.6): файл 5 Б показывал «Frosty не налаштований»
        byte[] key = raw.Take(16).ToArray();
        KeyManager.Instance.AddKey("Key1", key);
        if (raw.Length >= 32 + 0x4000) { KeyManager.Instance.AddKey("Key2", raw.Skip(16).Take(16).ToArray()); KeyManager.Instance.AddKey("Key3", raw.Skip(32).Take(0x4000).ToArray()); }
        else { KeyManager.Instance.AddKey("Key2", key); KeyManager.Instance.AddKey("Key3", key); }
        TypeLibrary.Initialize();
        var fs = new FileSystemManager(game.TrimEnd('\\') + "\\");
        foreach (FileSystemSource s in ProfilesLibrary.Sources) fs.AddSource(s.Path, s.SubDirs);
        // 29.11 (песочница-2 Unbound п.4): ключ нужной длины, но не тот (битая закачка, ключ другой игры) — Frosty бросал CryptographicException «Padding is invalid…»,
        // окно показывало «Неочікувана помилка» по-английски. Теперь — свое окно «Ключ не підходить» (index.html, keyWrong) с путем к файлу
        try { fs.Initialize(key); }
        catch (System.Security.Cryptography.CryptographicException e) { App.Log("key does not fit: " + e.Message); throw new UserError("keyWrong", keyPath); }
        var rm = new ResourceManager(fs); rm.SetLogger(lg); rm.Initialize();
        am = new AssetManager(fs, rm); am.SetLogger(lg);
        am.Initialize(false, null);
        Frosty.Core.App.FileSystemManager = fs; Frosty.Core.App.ResourceManager = rm; Frosty.Core.App.AssetManager = am;
        Frosty.Core.App.Logger = new Lg();
        App.Log("game loaded: ebx " + am.GetEbxCount());
        foreach (string a in new[] { GARAGE, FREEDRIVE, RACEDAY, RACENIGHT, WAVE_TPL })
            if (am.GetEbxEntry(a) == null) throw new UserError("gameChanged", "no " + a);
        if (am.GetResEntry(WAVE_TPL) == null) throw new UserError("gameChanged", "no res " + WAVE_TPL);
    }

    // ---------- extract: треки игры по контекстам + фоны окна ----------
    static void Extract()
    {
        Load();
        Say("STEP readTracks");
        var tracks = new List<object>();
        var assets = new Dictionary<string, EbxAsset>();
        foreach (var c in CTX)
        {
            EbxAsset a; if (!assets.TryGetValue(c.Asset, out a)) assets[c.Asset] = a = am.GetEbx(am.GetEbxEntry(c.Asset));
            int i = 0;
            foreach (object it in Items(Phrase(a, c.List)))
            {
                string name = Str(it, "Name");
                object seg = c.Phrase ? FirstSegment(it) : it;
                var nm = Pretty(seg != null ? Str(seg, "Name") : name);
                double dur = 0;
                try { dur = WaveSeconds(seg); } catch (Exception e) { App.Log("track length " + name + ": " + e.Message); }
                tracks.Add(new Dictionary<string, object> {
                    { "slot", Slot(c.Key, name) }, { "ctx", c.Key }, { "name", name }, { "artist", nm.Item1 }, { "title", nm.Item2 },
                    { "dur", Math.Round(dur, 1) }, { "order", i++ } });
            }
        }
        string ui = App.UiDir; Directory.CreateDirectory(Path.Combine(ui, "bg"));
        Say("STEP backgrounds");
        int k = 0;
        foreach (var b in BG)
        {
            Say("PCT " + (100 * k++ / BG.Length));
            try { SaveTexture(b[0], Path.Combine(ui, "bg", b[1]), int.Parse(b[2]), b[1].EndsWith(".png")); }
            catch (Exception e) { App.Log("background " + b[0] + ": " + e.Message); }
        }
        App.WriteJson(Path.Combine(ui, "tracks.json"), new Dictionary<string, object> {
            { "fingerprint", (string)job["fingerprint"] }, { "app", App.Version }, { "tracks", tracks }, { "when", DateTime.Now.ToString("s") } });
        Say("OK {\"tracks\":" + tracks.Count + "}");
    }

    public static string Slot(string ctx, string name) { return ctx + ":" + name; }

    // имя трека игры из имени сегмента: «DC_FelixJaehnBreakingBeattz_LIITA» -> («Felix Jaehn Breaking Beattz», «LIITA»)
    static Tuple<string, string> Pretty(string seg)
    {
        string s = System.Text.RegularExpressions.Regex.Replace(seg ?? "", @"^(S_)?(VS_)?(GA|DC|NC|DI|NI)_", "");
        string[] parts = s.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return Tuple.Create("", seg ?? "");
        Func<string, string> sp = x => System.Text.RegularExpressions.Regex.Replace(x, @"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ").Trim();
        if (parts.Length == 1) return Tuple.Create("", sp(parts[0]));
        return Tuple.Create(sp(parts[0]), string.Join(" ", parts.Skip(1).Select(sp)));
    }

    // длина песни игры: поле длины сегмента в RES ее ассета звука (SBle)
    static Dictionary<Guid, string> waveByGuid;
    static double WaveSeconds(object seg)
    {
        if (seg == null) return 0;
        var w = (PointerRef)Get(seg, "Wave");
        if (w.Type != PointerRefType.External) return 0;
        if (waveByGuid == null)   // ссылки на ассеты по GUID Frosty без полной индексации не находит — своя карта по папке музыки
        {
            waveByGuid = new Dictionary<Guid, string>();
            foreach (EbxAssetEntry ae in am.EnumerateEbx().Where(x => x.Name.StartsWith("audio/music/roboto/playlist/")).ToList())
                try { waveByGuid[am.GetEbx(ae).FileGuid] = ae.Name; } catch { }
        }
        string wn; if (!waveByGuid.TryGetValue(w.External.FileGuid, out wn)) return 0;
        ResAssetEntry r = am.GetResEntry(wn);
        if (r == null) return 0;
        byte[] b; using (Stream s = am.GetRes(r)) using (var ms = new MemoryStream()) { s.CopyTo(ms); b = ms.ToArray(); }
        var bank = SbleBank.Read(b);
        return BitConverter.ToSingle(BitConverter.GetBytes((uint)bank.F(SbleBank.DS_SEG, SEG_LEN).Vals[0]), 0);
    }

    static void SaveTexture(string ebxName, string path, int maxW, bool alpha)
    {
        EbxAssetEntry e = am.GetEbxEntry(ebxName);
        if (e == null) throw new Exception("missing " + ebxName);
        dynamic root = am.GetEbx(e).RootObject;
        ResAssetEntry re = am.GetResEntry((ulong)root.Resource);
        Texture t = am.GetResAs<Texture>(re);
        string fmt = t.PixelFormat.ToString();   // в Heat фоны — BC1 / BC3 (Bcn.cs), BC7 — как в Unbound
        bool bc7 = fmt.StartsWith("BC7"), bc1 = fmt.StartsWith("BC1"), bc3 = fmt.StartsWith("BC3");
        if (!bc7 && !bc1 && !bc3) throw new Exception("format " + fmt);
        byte[] data; using (var ms = new MemoryStream()) { t.Data.Position = 0; t.Data.CopyTo(ms); data = ms.ToArray(); }
        int w = t.Width, h = t.Height;
        int mip0 = ((w + 3) / 4) * ((h + 3) / 4) * (bc1 ? 8 : 16);
        if (data.Length < mip0) throw new Exception("not enough data " + data.Length + " < " + mip0);
        Img.Save(bc7 ? Bc7.Decode(data, w, h) : Bcn.Decode(data, w, h, bc3), w, h, path, maxW, alpha);
    }

    // ---------- build ----------
    static void Build()
    {
        var songs = ((ArrayList)job["songs"]).Cast<Dictionary<string, object>>().Select(d => App.Json.ConvertToType<Song>(d)).ToList();
        var choiceRaw = (Dictionary<string, object>)job["choice"];
        var choice = choiceRaw.ToDictionary(k => k.Key, k => ((ArrayList)k.Value).Cast<object>().Select(Convert.ToBoolean).ToArray());
        string outPath = (string)job["out"];
        songs = songs.Where(s => s.Any()).ToList();

        // 1) звук своих песен
        var encDirs = new List<string>();
        int n = 0;
        foreach (var s in songs)
        {
            n++;
            Tell("encode " + n + "/" + songs.Count + " · " + Clean(s.title), n - 1, songs.Count);
            encDirs.Add(Audio.Prepare(s, piece => Say("STEP encode " + n + "/" + songs.Count + " · " + Clean(s.title) + " · " + piece)));
        }

        // 2) игра
        Load();
        object un; unite = job.TryGetValue("unite", out un) && un != null && Convert.ToBoolean(un);
        // 02.12: в режиме UNITE основа 4 ассетов музыки — версия из мода UNITE у человека в Mods (его названия треков и добавленные песни остаются); нет — из игры
        var uBase = unite ? UniteBase() : new Dictionary<string, EbxAsset>();
        var assets = new Dictionary<string, EbxAsset>();
        foreach (var c in CTX) if (!assets.ContainsKey(c.Asset)) { EbxAsset ub; assets[c.Asset] = uBase.TryGetValue(c.Asset, out ub) ? ub : am.GetEbx(am.GetEbxEntry(c.Asset)); }
        // образцы — до правок списков (трек-образец могут выключить)
        object gaPhr = ByName(assets[GARAGE], "MusicPhraseData", GA_PHR);
        var segTpl = new Dictionary<string, object>();
        foreach (var c in CTX) if (!c.Phrase) segTpl[c.Key] = Items(Phrase(assets[c.Asset], c.List)).First();

        // 2b) режим UNITE (FMM 1.0.6.x): своя песня занимает волну трека игры — какие треки вытесняются (UnitePlan)
        var displaced = new HashSet<string>(); var displacedWaves = new HashSet<string>();
        List<string> songWaves = unite ? UnitePlan(assets, songs, choice, displaced, displacedWaves) : null;

        // 3) треки игры: выключенные — вон из списка (нет в choice = включен); в UNITE — и вытесненные своими песнями
        Say("STEP logic");
        var on = new Dictionary<string, int>();
        var origItems = new Dictionary<string, List<object>>();
        foreach (var c in CTX)
        {
            IList list = (IList)Get(Phrase(assets[c.Asset], c.List), "Playables");
            origItems[c.Key] = list.Cast<object>().ToList();
            int before = list.Count;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                bool[] f; string slot = Slot(c.Key, Str(((PointerRef)list[i]).Internal, "Name"));
                if ((choice.TryGetValue(slot, out f) && f.Length > 0 && !f[0]) || displaced.Contains(slot)
                    || (unite && displacedWaves.Contains(WaveName(SegOf(((PointerRef)list[i]).Internal)) ?? ""))) list.RemoveAt(i);   // UNITE: любой элемент на занятую нами волну (и добавленный модом UNITE)
            }
            on[c.Key] = list.Count;
            if (before != list.Count) App.Log("ctx " + c.Key + ": game tracks " + before + " -> " + list.Count);
        }

        // 3b) вступления игры — только у включенных треков игры (раньше — внутри Intros, после своих песен; порядок на результат не влияет).
        // UNITE (02.12, тест FULL): петель выезда у игры 12, а песен гаража до 58 — недостающие петли берем из волн снятых вступлений (UniteVsFromIntros)
        IntrosOff(assets, origItems);
        if (unite) UniteVsFromIntros(songs, encDirs);

        // 4) свои песни: ассет звука + сегмент / фраза в каждый выбранный контекст
        int own = 0;
        for (int i = 0; i < songs.Count; i++)
        {
            var s = songs[i];
            Tell("bank " + (i + 1) + "/" + songs.Count + " · " + Clean(s.title), i, songs.Count, true);
            s.trackName = TrackName(s, i + 1);
            byte[] sps = File.ReadAllBytes(Path.Combine(encDirs[i], "A.sps"));
            var wave = unite ? ReplaceWave(songWaves[i], sps) : AddWave(s.trackName, sps);
            string title = Game(Music.Cut(Clean(s.title), Music.MaxTitle)), artist = Game(Music.Cut(Clean(s.artist), Music.MaxArtist));
            if (title == "") title = "Track " + (i + 1);
            if (unite) { uniteSongWave[i] = wave; uniteSongName[i] = Tuple.Create(title, artist); }   // 02.12 FULL3: волна песни — для миссий / первой ночи (UniteEverywhere)
            bool[] fl = s.Flags();
            // 19.11: свой кусок выезда из гаража (V.sps) — отдельный ассет звука, как vs_<песня>_loop у игры; нет — петля выезда = вся песня (как раньше)
            string vsFile = Path.Combine(encDirs[i], "V.sps");
            Tuple<Guid, Guid> vsWave = !s.VsPiece() || !File.Exists(vsFile) ? null
                : unite ? (vsPool.Count > 0 ? (uniteVsLast = ReplaceWave(vsPool.Dequeue(), File.ReadAllBytes(vsFile))) : uniteVsLast)   // UNITE: своя волна петли; кончились — петля прошлой песни
                : AddWave(s.trackName + "_VS_Loop", File.ReadAllBytes(vsFile));
            if (unite && s.VsPiece() && vsWave != null && vsWave == uniteVsLast && vsPool.Count == 0) App.Log("UNITE: " + s.trackName + " - exit loop shared (no free wave)");
            for (int k = 0; k < CTX.Length; k++)
            {
                if (!fl[k]) continue;
                var c = CTX[k];
                EbxAsset a = assets[c.Asset];
                object item = c.Phrase ? (object)NewPhrase(a, gaPhr, s.trackName, wave, title, artist, vsWave) : NewSegment(a, segTpl[c.Key], "S_" + s.trackName, wave, title, artist);
                ((IList)Get(Phrase(a, c.List), "Playables")).Add(new PointerRef(item));
                a.AddDependency(wave.Item1);
                if (c.Phrase && vsWave != null) a.AddDependency(vsWave.Item1);
                on[c.Key]++;
            }
            own++;
            App.Log("song " + s.trackName + " (" + artist + " - " + title + "): " + sps.Length + " B, contexts " + string.Join(",", CTX.Where((c, k) => fl[k]).Select(c => c.Key)));
        }

        // 4b) старт гонки (v2): вступления игры — только у включенных треков игры; свои — у песен с меткой GO
        Intros(assets, songs, encDirs, choice, origItems);
        object spk; if (job.TryGetValue("speakersDb", out spk) && spk != null) SpeakersDb(Convert.ToDouble(spk));

        // пустой список ломает выбор музыки — в таком контексте возвращаем треки игры как были (только этот список: день и ночь города — один ассет)
        foreach (var c in CTX.Where(c => on[c.Key] == 0))
        {
            IList list = (IList)Get(Phrase(assets[c.Asset], c.List), "Playables");
            // UNITE: вытесненные треки назад не ставим — на их волнах уже наш звук (под названием игры); не осталось ни одного — все как было (в логе)
            var back = origItems[c.Key].Where(x => !displaced.Contains(Slot(c.Key, Str(((PointerRef)x).Internal, "Name"))) && !displacedWaves.Contains(WaveName(SegOf(((PointerRef)x).Internal)) ?? "")).ToList();
            if (back.Count == 0) { back = origItems[c.Key]; if (unite) App.Log("ctx " + c.Key + ": WARN all game tracks displaced - restored anyway"); }
            list.Clear(); foreach (object x in back) list.Add(x);
            on[c.Key] = list.Count;
            App.Log("ctx " + c.Key + ": empty - game tracks restored (" + list.Count + ")");
        }
        // 02.12 FULL3 (Ваня: «чтоб музыка играла везде»): погони, миссии сюжета, первая ночь, финиш днем — только UNITE
        if (unite) UniteEverywhere(assets, songs, songWaves);
        foreach (var kv in assets) am.ModifyEbx(kv.Key, kv.Value);
        // Ана и диктор меню — пункт меню окна «Без диктора» (Settings.muteVo → job.muteVo). 15.11 вместе с правкой меню повесило загрузку; одна глушилка в игре не проверена
        object mv; bool muteAll = job.TryGetValue("muteVo", out mv) && mv != null && Convert.ToBoolean(mv);
        int voLangs = muteAll ? MuteVo(VO_LANGS, VO_SETS) : 0;
        // UNITE: звук наших песен лежит в чанках фраз narrative других языков (NextChunk) — таблицы этих языков в тишину, иначе вместо фразы заиграл бы кусок песни
        if (unite && hijUsed.Count > 0 && !muteAll) MuteVo(hijUsed.ToArray(), new[] { "narrative" });

        // 5) мод
        Say("STEP writeMod");
        var ms = new Frosty.Core.Mod.ModSettings();
        ms.Title = job.ContainsKey("title") ? (string)job["title"] : "Heat Soundtrack"; ms.Author = "Kitivski + Claude"; ms.Category = "Audio"; ms.Version = App.Version;
        ms.Description = (job.ContainsKey("preset") ? "Profile: " + Clean((string)job["preset"]) + ". " : "") + (songs.Count > 0 ? "Own songs: " + string.Join(", ", songs.Select(s => Clean(s.artist) + " - " + Clean(s.title))) + ". " : "")
            + "Tracks: garage " + on["garage"] + ", city day " + on["cityDay"] + ", city night " + on["cityNight"] + ", race day " + on["raceDay"] + ", race night " + on["raceNight"]
            + (voLangs > 0 ? ". In-drive chatter (Ana, crew, hints) and menu narrator muted, cutscenes untouched" : "")
            + (unite ? ". UNITE / Frosty Mod Manager 1.0.6.x mode: own songs replace " + songWaves.Count + " game tracks" + (uniteBaseFile != null ? ", music lists built on " + Clean(uniteBaseFile) + " - place this mod BELOW it" : "") + (hijUsed.Count > 0 && !muteAll ? "; in-drive chatter muted in: " + string.Join(", ", hijUsed) : "")
                + (uniteWhere.Count > 0 ? "; own songs also in: " + string.Join(", ", uniteWhere) : "") : "")
            + ". Made with Heat Soundtrack (fan-made, not affiliated with EA).";
        ms.Icon = ModIcon();
        Frosty.Core.Config.Load(Path.Combine(App.FrostyDir, "config.json"));
        Frosty.Core.App.SelectedProfile = App.Profile;
        if (Frosty.Core.App.PluginManager == null) Frosty.Core.App.PluginManager = new Frosty.Core.PluginManager(new Lg(), (Frosty.Core.PluginManagerType)0);
        string tmp = Path.Combine(App.DataDir, "build.fbmod");
        if (File.Exists(tmp)) File.Delete(tmp);
        new Frosty.Core.FrostyProject().WriteToMod(tmp, ms);
        if (!File.Exists(tmp) || new FileInfo(tmp).Length < 1000) throw new Exception("mod was not written");
        // UNITE: официальный FMM 1.0.6.x читает только формат v5 (Fbmod.cs); заодно проверка — ни одного нового ассета
        // 02.12 FULL3: music_control (ворота погони) — в мод сырыми байтами игры с правкой 1 байта, не писателем Frosty (UnitePursuit)
        if (unite) { string v5 = tmp + ".v5"; Fbmod.ToV5(tmp, v5, uniteRaw); File.Delete(tmp); File.Move(v5, tmp); if (uniteRaw.Count > 0) Fbmod.CheckRaw(tmp, uniteRaw); }
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        // копия рядом (.part — Mod Manager его не видит) и подмена одним шагом: остановили посреди копирования — старый мод в Mods цел
        string part = outPath + ".part";
        try { File.Copy(tmp, part, true); if (File.Exists(outPath)) File.Replace(part, outPath, null); else File.Move(part, outPath); }
        catch (IOException e) { App.Log("copy mod: " + e.Message); try { File.Delete(part); } catch { } throw new UserError("modLocked", outPath); }
        File.Delete(tmp);
        var res = new Dictionary<string, object> { { "path", outPath }, { "size", new FileInfo(outPath).Length }, { "songs", own } };
        if (unite) { res["unite"] = true; res["replaced"] = songWaves.Count; res["voMuted"] = muteAll ? "" : string.Join(", ", hijUsed); res["uniteBase"] = uniteBaseFile; }
        foreach (var c in CTX) res[c.Key] = on[c.Key];
        Say("OK " + App.Json.Serialize(res));
    }

    // ассет звука своей песни: копия песни города (EBX NewWaveAsset + RES SBle) со своим чанком. Возвращает (GUID файла, GUID корня)
    static Tuple<Guid, Guid> AddWave(string trackName, byte[] sps)
    {
        if (sps.Length < 16 || BE32(sps, 0) != 0x4800000c || sps[4] != 0x16) throw new Exception(trackName + ": not EA Layer3 v2 PCM");
        uint rate = BE32(sps, 4) & 0x3FFFF, samples = BE32(sps, 8) & 0x3FFFFFFF;
        if (rate != Audio.SR) throw new Exception("sample rate " + rate);
        EbxAssetEntry srcE = am.GetEbxEntry(WAVE_TPL); ResAssetEntry srcR = am.GetResEntry(WAVE_TPL);
        byte[] orig; using (Stream st = am.GetRes(srcR)) using (var m = new MemoryStream()) { st.CopyTo(m); orig = m.ToArray(); }
        SbleBank bank = SbleBank.Read(orig);
        if (!bank.Write().SequenceEqual(orig)) throw new UserError("gameChanged", "wave round-trip " + WAVE_TPL);
        if (bank[SbleBank.DS_CHK].Count != 1 || bank[SbleBank.DS_SEG].Count != 1) throw new UserError("gameChanged", "wave layout " + WAVE_TPL);
        var gv = bank.F(SbleBank.DS_CHK, CHK_GUID).Vals;
        ChunkAssetEntry tc = am.GetChunkEntry(new Guid(bank.Data.Skip((int)gv[0] - 1).Take(16).ToArray()));
        if (tc == null) throw new UserError("gameChanged", "wave chunk " + WAVE_TPL);
        Guid cg = am.AddChunk(sps, null, null, tc.Bundles.ToArray());
        ChunkAssetEntry ce = am.GetChunkEntry(cg);
        ce.AddedSuperBundles.AddRange(tc.SuperBundles); ce.H32 = tc.H32; ce.FirstMip = tc.FirstMip;
        Array.Copy(cg.ToByteArray(), 0, bank.Data, (int)gv[0] - 1, 16);
        // поля образца — одно значение на поле (st 0): Write пишет Sp2, а не Vals → после правки Vals обязательно Restore (баг 14.11: длина и размер оставались от образца)
        ulong lenBits = BitConverter.ToUInt32(BitConverter.GetBytes(samples / (float)rate), 0);
        ulong oldId = bank.F(SbleBank.DS_VAR, WAVE_ID).Vals[0], id;
        do { id = BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(), 0); } while (id == 0 || id == oldId || !waveIds.Add(id));
        var set = new[] { Tuple.Create(SbleBank.DS_CHK, CHK_SIZE, (ulong)sps.Length), Tuple.Create(SbleBank.DS_SEG, SEG_LEN, lenBits),
                          Tuple.Create(SbleBank.DS_SEL, WAVE_ID, id), Tuple.Create(SbleBank.DS_VAR, WAVE_ID, id) };
        foreach (var t in set) { var f = bank.F(t.Item1, t.Item2); for (int k = 0; k < f.Vals.Count; k++) f.Vals[k] = t.Item3; SbleBank.Restore(f); }

        EbxAsset be = am.GetEbx(srcE, true);   // true = свежая копия ОРИГИНАЛА (грабли Unbound 12.11: иначе все копии — один объект)
        be.SetFileGuid(Guid.NewGuid());
        dynamic root = be.RootObject;
        // правило выбора: у песен игры [29] Once, история 6, общая на гараж / город / гонки (audiosystem_nfs20_selectionbehaviors) —
        // сыгранная песня не выбирается, пока ее не вытеснят 6 других → 3 песни = 3 и тишина. У петель игры (меню, VS, погоня) правила нет (null).
        // Наши — без правила: проверено в игре 15.11 (Ваня: «лупы остались, история все портила»)
        root.DefaultSelectionBehavior = new PointerRef();
        string assetName = "Audio/Music/Roboto/Playlist/" + trackName, entryName = assetName.ToLowerInvariant();
        root.Name = assetName;
        Guid rg = Utils.GenerateDeterministicGuid(be.Objects, (Type)root.GetType(), be.FileGuid);
        root.SetInstanceGuid(new AssetClassGuid(rg, -1));
        bank.SetKey(SbleBank.KeyOf(rg));
        byte[] nb = bank.Write();
        var back = SbleBank.Read(nb);
        if (!back.Write().SequenceEqual(nb)) throw new Exception(trackName + ": wave does not read back byte for byte");
        foreach (var t in set) if (back.F(t.Item1, t.Item2).Vals.Any(v => v != t.Item3)) throw new Exception(trackName + ": wave field " + t.Item2.ToString("X8") + " not written");
        App.Log("wave " + trackName + ": " + (samples / (float)rate).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s, " + sps.Length + " B, id " + id);
        var chunks = (IList)((object)root).GetType().GetProperty("Chunks").GetValue(root);
        Type ct = chunks[0].GetType(); chunks.Clear();
        object c0 = Activator.CreateInstance(ct);
        ct.GetProperty("ChunkId").SetValue(c0, cg);
        var psz = ct.GetProperty("ChunkSize"); psz.SetValue(c0, Convert.ChangeType(sps.Length, psz.PropertyType));
        chunks.Add(c0);
        EbxAssetEntry newE = am.AddEbx(entryName, be, srcE.Bundles.ToArray());
        ResAssetEntry newR = am.AddRes(entryName, (ResourceType)srcR.ResType, rg.ToByteArray(), nb, srcR.Bundles.ToArray());   // ResMeta = GUID корня
        newE.LinkAsset(newR);
        foreach (var lst in new[] { newE.AddedBundles, newR.AddedBundles }) { var u = lst.Distinct().ToList(); lst.Clear(); lst.AddRange(u); }
        am.ModifyEbx(entryName, be);
        return Tuple.Create(be.FileGuid, rg);
    }

    // ---------- режим UNITE: официальный Frosty Mod Manager 1.0.6.x (02.12.2026, разбор — tasks/2026-11-22-heat-unite-sovmestimost.md) ----------
    // Исполнитель Heat в 1.0.6.x (HeatBundle.cs) умеет только ЗАМЕНИТЬ (Modify) то, что уже есть, и TOC-чанки — только из Patch-TOC, где запись patch=1
    // и каталог = каталог суперабандла (новые cas он пишет туда, номер каталога в записи не трогает). Звук песен игры лежит в Data-TOC → его 1.0.6.x не заменит.
    // Поэтому: своя песня занимает ВОЛНУ трека игры (EBX + RES заменяем: свой чанк, размер, длина, без правила выбора), а звук кладем в чужой TOC-чанк,
    // который 1.0.6.x пишет верно, — чанк фразы narrative другого языка (jp, it, pl…); таблицу этого языка — в тишину. Новых ассетов в моде нет (Fbmod.ToV5 проверяет).
    // Проверено без игры: зонд на DLL самих 1.0.6.2 / 1.0.6.3 (outputs/nfs-heat/unite-1.0.6/zond). В игре — тест Вани.
    static bool unite;
    static readonly Queue<string> vsPool = new Queue<string>();                          // волны петель выезда вытесненных треков гаража
    static readonly List<string> hijUsed = new List<string>();                           // языки, чьи чанки narrative заняли песни
    static readonly string[] HIJ_LANGS = { "jp", "it", "pl", "fr", "de", "es", "ru" };   // английский — никогда (его чанки в loc/en, и он у большинства)

    class UCand { public string Ctx, Slot, Wave, Vs; public bool On, City; public int Order; }

    // имя ассета звука по ссылке Wave сегмента (своя карта GUID -> имя по папке музыки Roboto: playlist + raceintros)
    static Dictionary<Guid, string> waveAll;
    static string WaveName(object seg)
    {
        if (seg == null) return null;
        var w = (PointerRef)Get(seg, "Wave");
        if (w.Type != PointerRefType.External) return null;
        if (waveAll == null)
        {
            waveAll = new Dictionary<Guid, string>();
            foreach (EbxAssetEntry ae in am.EnumerateEbx().Where(x => x.Name.StartsWith("audio/music/roboto/playlist/") || x.Name.StartsWith("audio/music/roboto/raceintros/")).ToList())
                try { waveAll[am.GetEbx(ae).FileGuid] = ae.Name; } catch { }
        }
        string n; return waveAll.TryGetValue(w.External.FileGuid, out n) ? n : null;
    }

    // какая волна трека игры достается каждой своей песне. Сначала треки, которые человек сам выключил, потом включенные (они уходят из списков — displaced).
    // Песня города — только на волну песни города (она еще в бандле robotoprogression, как образец обычного режима); остальные — лучше своего места.
    static List<string> UnitePlan(Dictionary<string, EbxAsset> assets, List<Song> songs, Dictionary<string, bool[]> choice, HashSet<string> displaced, HashSet<string> displacedWaves)
    {
        var cand = new List<UCand>();
        foreach (var c in CTX)
        {
            int k = 0;
            foreach (object it in Items(Phrase(assets[c.Asset], c.List)))
            {
                object seg = SegOf(it);   // 02.12: у UNITE в списке города бывает фраза гаража (P_NGHTMRE_ZHU), не сегмент
                string wn = WaveName(seg);
                string slot = Slot(c.Key, Str(it, "Name"));
                bool[] f; bool on = !(choice.TryGetValue(slot, out f) && f.Length > 0 && !f[0]);
                // та же волна еще в одном месте (UNITE копирует песни гонок / гаража в город): кандидат один; человек выключил хоть одно вхождение — считаем выключенной
                var same = wn == null ? null : cand.FirstOrDefault(x => x.Wave == wn);
                if (same != null) { if (!on) same.On = false; continue; }
                if (wn == null || am.GetResEntry(wn) == null) continue;
                bool city = am.GetEbxEntry(wn).Bundles.Any(b => am.GetBundleEntry(b).Name.ToLowerInvariant().Contains("robotoprogression"));
                string vs = null;
                if (c.Phrase && it.GetType().Name == "MusicPhraseData") { object fo = ((PointerRef)Get(it, "FollowOnPlayable")).Internal; vs = fo == null ? null : WaveName(FirstSegment(fo)); }
                cand.Add(new UCand { Ctx = c.Key, Slot = slot, Wave = wn, Vs = vs, On = on, City = city, Order = k++ });
            }
        }
        int cityMax = cand.Count(x => x.City), citySongs = songs.Count(s => s.cityDay || s.cityNight);
        App.Log("UNITE: game waves " + cand.Count + " (city " + cityMax + "), own songs " + songs.Count + " (city " + citySongs + ")");
        if (songs.Count > cand.Count) throw new UserError("uniteTooMany", songs.Count + " / " + cand.Count);
        if (citySongs > cityMax) throw new UserError("uniteCity", citySongs + " / " + cityMax);
        var res = new string[songs.Count]; var used = new HashSet<UCand>();
        foreach (bool cityPass in new[] { true, false })
            for (int i = 0; i < songs.Count; i++)
            {
                var s = songs[i]; bool isCity = s.cityDay || s.cityNight;
                if (isCity != cityPass) continue;
                bool[] fl = s.Flags(); int first = Array.IndexOf(fl, true);
                string home = first >= 0 ? CTX[first].Key : "";
                var pick = cand.Where(x => !used.Contains(x) && (!isCity || x.City))
                    .OrderBy(x => x.On ? 1 : 0).ThenBy(x => fl[Array.IndexOf(Song.Ctx, x.Ctx)] ? 0 : x.Ctx == home ? 1 : 2).ThenBy(x => isCity ? 0 : x.City ? 1 : 0).ThenBy(x => x.Order).FirstOrDefault();
                if (pick == null) throw new UserError("uniteTooMany", songs.Count + " / " + cand.Count);
                used.Add(pick); res[i] = pick.Wave; displaced.Add(pick.Slot); displacedWaves.Add(pick.Wave);
                App.Log("UNITE: song " + (i + 1) + " -> " + pick.Wave + " (" + pick.Slot + (pick.On ? ", was on" : ", was off") + ")");
            }
        // петли выезда: от вытесненных и выключенных треков гаража; кроме тех, на которые ссылается фраза в другом месте (UNITE: P_NGHTMRE_ZHU в городе ночью)
        var vsElsewhere = new HashSet<string>();
        foreach (var c in CTX.Where(c => !c.Phrase))
            foreach (object it in Items(Phrase(assets[c.Asset], c.List)).Where(x => x.GetType().Name == "MusicPhraseData"))
            { object fo = ((PointerRef)Get(it, "FollowOnPlayable")).Internal; string w = fo == null ? null : WaveName(FirstSegment(fo)); if (w != null) vsElsewhere.Add(w); }
        foreach (var x in cand.Where(x => x.Vs != null && (used.Contains(x) || !x.On) && !vsElsewhere.Contains(x.Vs))) vsPool.Enqueue(x.Vs);
        return res.ToList();
    }

    // элемент списка -> сегмент (фраза гаража -> ее первый сегмент)
    static object SegOf(object it) { return it == null ? null : it.GetType().Name == "MusicPhraseData" ? FirstSegment(it) : it.GetType().Name == "MusicSegmentData" ? it : null; }

    // 02.12: основа 4 ассетов музыки в режиме UNITE — из мода UNITE, который лежит у человека в Mods\NeedForSpeedHeat (FMM 1.0.6.x ставит туда моды пака).
    // UNITE Heat 3.5 меняет в них названия 65 треков и добавляет песни в город / ночные гонки (разбор outputs/nfs-heat/unite-1.0.6/razbor/unite-heat-3.5/). Наш мод в FMM
    // идет ниже UNITE и заменяет эти ассеты целиком — строим его поверх версии UNITE, чтобы она не пропала. Мод UNITE = в названии или имени файла «UNITE» и правит
    // хоть один из 4 ассетов; несколько — самый свежий файл. Сам UNITE никуда не копируем. Нет / не читается — основа из игры, как раньше.
    static Dictionary<string, EbxAsset> UniteBase()
    {
        var res = new Dictionary<string, EbxAsset>();
        try
        {
            var want = new HashSet<string>(CTX.Select(c => c.Asset));
            string fmm = job.ContainsKey("fmm") ? job["fmm"] as string : null, outp = job.ContainsKey("out") ? job["out"] as string : null;
            string dir = string.IsNullOrEmpty(fmm) ? null : Find.ModsDir(fmm);
            if (dir == null || !Directory.Exists(dir)) return res;
            string best = null; DateTime bestT = DateTime.MinValue;
            foreach (string p in Directory.GetFiles(dir, "*.fbmod"))
            {
                if (outp != null && string.Equals(Path.GetFullPath(p), Path.GetFullPath(outp), StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    using (var st = File.OpenRead(p)) using (var r = new Frosty.Core.IO.FrostyModReader(st))
                    {
                        if (!r.IsValid) continue;
                        var d = r.ReadModDetails(); string title = d != null ? d.Title ?? "" : "", author = d != null ? d.Author ?? "" : "";
                        // 02.12: свои моды (Heat Soundtrack, в т.ч. тесты «HeatSoundtrack_UNITE_TEST») — не основа, хоть в имени и есть «UNITE»
                        if (author == "Kitivski + Claude" || title.StartsWith("Heat Soundtrack", StringComparison.OrdinalIgnoreCase)) continue;
                        if (title.IndexOf("UNITE", StringComparison.OrdinalIgnoreCase) < 0 && Path.GetFileName(p).IndexOf("UNITE", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (!r.ReadResources().Any(x => x.Type == Frosty.Core.Mod.ModResourceType.Ebx && want.Contains(x.Name.ToLowerInvariant()))) continue;
                        DateTime t = File.GetLastWriteTimeUtc(p);
                        App.Log("UNITE base: candidate " + Path.GetFileName(p) + " (" + title + ")");
                        if (best == null || t > bestT) { best = p; bestT = t; }
                    }
                }
                catch (Exception e) { App.Log("UNITE base: skip " + Path.GetFileName(p) + ": " + e.Message); }
            }
            if (best == null) { App.Log("UNITE base: no UNITE mod in " + dir + " - music from the game"); return res; }
            using (var st = File.OpenRead(best)) using (var r = new Frosty.Core.IO.FrostyModReader(st))
            {
                r.ReadModDetails();
                foreach (var x in r.ReadResources().Where(x => x.Type == Frosty.Core.Mod.ModResourceType.Ebx && want.Contains(x.Name.ToLowerInvariant())).ToList())
                {
                    byte[] data; using (var cr = new CasReader(new MemoryStream(r.GetResourceData(x)), null)) data = cr.Read();
                    EbxAsset a; using (var er = EbxReader.CreateReader(new MemoryStream(data), Frosty.Core.App.FileSystemManager, true)) a = er.ReadAsset<EbxAsset>();
                    if (a.FileGuid != am.GetEbx(am.GetEbxEntry(x.Name.ToLowerInvariant())).FileGuid) { App.Log("UNITE base: " + x.Name + " - other file guid, skipped"); continue; }
                    res[x.Name.ToLowerInvariant()] = a;
                    App.Log("UNITE base: " + x.Name + " from " + Path.GetFileName(best) + " (" + a.Objects.Count() + " objects)");
                }
            }
            if (res.Count > 0) uniteBaseFile = Path.GetFileName(best);
        }
        catch (Exception e) { App.Log("UNITE base: failed, music from the game: " + e); res.Clear(); uniteBaseFile = null; }
        return res;
    }
    static string uniteBaseFile;

    // своя песня в волне трека игры (UNITE): EBX — ChunkId / ChunkSize, без правила выбора; RES (SBle) — GUID чанка, размер, длина; звук — в чужой TOC-чанк (NextChunk).
    // Id звука и ключ банка — как у волны игры (у каждой свой). Возвращает (GUID файла, GUID корня) — как AddWave.
    static Tuple<Guid, Guid> ReplaceWave(string name, byte[] sps)
    {
        if (sps.Length < 16 || BE32(sps, 0) != 0x4800000c || sps[4] != 0x16) throw new Exception(name + ": not EA Layer3 v2 PCM");
        uint rate = BE32(sps, 4) & 0x3FFFF, samples = BE32(sps, 8) & 0x3FFFFFFF;
        if (rate != Audio.SR) throw new Exception("sample rate " + rate);
        EbxAssetEntry we = am.GetEbxEntry(name); ResAssetEntry wr = am.GetResEntry(name);
        if (we == null || wr == null) throw new UserError("gameChanged", "no wave " + name);
        byte[] orig; using (Stream st = am.GetRes(wr)) using (var m = new MemoryStream()) { st.CopyTo(m); orig = m.ToArray(); }
        SbleBank bank = SbleBank.Read(orig);
        if (!bank.Write().SequenceEqual(orig)) throw new UserError("gameChanged", "wave round-trip " + name);
        if (bank[SbleBank.DS_CHK].Count != 1 || bank[SbleBank.DS_SEG].Count != 1) throw new UserError("gameChanged", "wave layout " + name);
        Guid chunk = NextChunk();
        var gv = bank.F(SbleBank.DS_CHK, CHK_GUID).Vals;
        Array.Copy(chunk.ToByteArray(), 0, bank.Data, (int)gv[0] - 1, 16);
        ulong lenBits = BitConverter.ToUInt32(BitConverter.GetBytes(samples / (float)rate), 0);
        var set = new[] { Tuple.Create(SbleBank.DS_CHK, CHK_SIZE, (ulong)sps.Length), Tuple.Create(SbleBank.DS_SEG, SEG_LEN, lenBits) };
        foreach (var t in set) { var f = bank.F(t.Item1, t.Item2); for (int k = 0; k < f.Vals.Count; k++) f.Vals[k] = t.Item3; SbleBank.Restore(f); }
        byte[] nb = bank.Write();
        var back = SbleBank.Read(nb);
        if (!back.Write().SequenceEqual(nb)) throw new Exception(name + ": wave does not read back byte for byte");
        foreach (var t in set) if (back.F(t.Item1, t.Item2).Vals.Any(v => v != t.Item3)) throw new Exception(name + ": wave field " + t.Item2.ToString("X8") + " not written");
        if (new Guid(back.Data.Skip((int)back.F(SbleBank.DS_CHK, CHK_GUID).Vals[0] - 1).Take(16).ToArray()) != chunk) throw new Exception(name + ": chunk guid not written");
        am.ModifyRes(name, nb);
        EbxAsset be = am.GetEbx(we);
        dynamic root = be.RootObject;
        root.DefaultSelectionBehavior = new PointerRef();   // как у своих песен обычного режима: без правила «Once, история 6»
        var chunks = (IList)((object)root).GetType().GetProperty("Chunks").GetValue(root);
        Type ct = chunks[0].GetType(); chunks.Clear();
        object c0 = Activator.CreateInstance(ct);
        ct.GetProperty("ChunkId").SetValue(c0, chunk);
        var psz = ct.GetProperty("ChunkSize"); psz.SetValue(c0, Convert.ChangeType(sps.Length, psz.PropertyType));
        chunks.Add(c0);
        am.ModifyEbx(name, be);
        am.ModifyChunk(chunk, sps);
        Guid rg = ((dynamic)root).GetInstanceGuid().ExportedGuid;
        App.Log("UNITE wave " + name + ": chunk -> " + chunk + ", " + (samples / (float)rate).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s, " + sps.Length + " B");
        return Tuple.Create(be.FileGuid, rg);
    }

    // следующий чужой TOC-чанк: фразы narrative языков HIJ_LANGS (кроме silence_100ms), чей чанк во всех Patch-TOC chunks0..2 — patch=1 и каталог суперабандла
    static HashSet<Guid> okChunks; static int hijLang; static string[] hijOrder; static readonly Queue<Guid> hijQ = new Queue<Guid>(); static readonly HashSet<Guid> hijTaken = new HashSet<Guid>();
    static Guid NextChunk()
    {
        if (okChunks == null)
        {
            okChunks = PatchTocChunks();
            // язык окна человека (ja -> jp, ru, de…) — в самый конец: скорее всего, это и его озвучка в игре
            object lg; string ui = job.TryGetValue("lang", out lg) ? lg as string : null, vo = ui == "ja" ? "jp" : ui;
            hijOrder = HIJ_LANGS.OrderBy(x => x == vo ? 1 : 0).ToArray();
        }
        while (hijQ.Count == 0)
        {
            if (hijLang >= hijOrder.Length) throw new UserError("uniteTooMany", "-");
            string l = hijOrder[hijLang++], pre = "audio/vo/narrative/content/" + l + "/";
            int n = 0;
            foreach (EbxAssetEntry e in am.EnumerateEbx().Where(x => x.Name.StartsWith(pre) && !x.Name.EndsWith("/silence_100ms")).OrderBy(x => x.Name, StringComparer.Ordinal).ToList())
            {
                object root; try { root = am.GetEbx(e).RootObject; } catch { continue; }
                var pc = root.GetType().GetProperty("Chunks"); if (pc == null) continue;
                var list = ((IEnumerable)pc.GetValue(root)).Cast<object>().ToList();
                if (list.Count != 1) continue;
                Guid id = (Guid)list[0].GetType().GetProperty("ChunkId").GetValue(list[0]);
                if (!okChunks.Contains(id) || !hijTaken.Add(id)) continue;
                hijQ.Enqueue(id); n++;
            }
            App.Log("UNITE: narrative " + l + " - " + n + " chunks usable");
            if (n > 0) hijUsed.Add(l);
        }
        return hijQ.Dequeue();
    }

    // Patch-TOC суперабандлов chunks0..2 (формат — как TocFile в HeatBundle.cs 1.0.6.x): GUID -> годен, если КАЖДАЯ его запись patch=1 и каталог = каталог суперабандла
    static HashSet<Guid> PatchTocChunks()
    {
        var fs = Frosty.Core.App.FileSystemManager;
        var ok = new Dictionary<Guid, bool>();
        foreach (string sb in new[] { "win32/chunks0", "win32/chunks1", "win32/chunks2" })
        {
            string p = Path.Combine(((string)job["game"]).TrimEnd('\\'), "Patch", "Win32", sb.Substring(6) + ".toc");
            if (!File.Exists(p)) continue;
            int ci = fs.GetCatalogIndex(fs.GetCatalogFromSuperBundle(sb));
            byte[] b = File.ReadAllBytes(p);
            const int H = 0x22C;
            Func<int, int> be = o => (int)BE32(b, o);
            int cgo = be(H + 16) + H, cc = be(H + 20), cdo = be(H + 24) + H;
            var byIdx = new Dictionary<int, Guid>();
            for (int i = 0; i < cc; i++)
            {
                int q = cgo + 20 * i;
                byte[] g = new byte[16]; for (int k = 0; k < 16; k++) g[k] = b[q + 15 - k];
                byIdx[(be(q + 16) & 0xFFFFFF) / 3] = new Guid(g);
            }
            for (int i = 0; i < cc; i++)
            {
                Guid g; if (!byIdx.TryGetValue(i, out g)) continue;
                int q = cdo + 12 * i;
                bool good = b[q + 1] == 1 && b[q + 2] == ci;
                bool was; ok[g] = ok.TryGetValue(g, out was) ? was && good : good;
            }
        }
        var res = new HashSet<Guid>(ok.Where(kv => kv.Value).Select(kv => kv.Key));
        App.Log("UNITE: Patch TOC chunks usable by FMM 1.0.6.x: " + res.Count);
        if (res.Count == 0) throw new UserError("gameChanged", "no Patch TOC chunks");
        return res;
    }

    // сегмент своей песни (город / гонка): копия сегмента-образца этого списка + своя MusicMetadata
    static object NewSegment(EbxAsset a, object tpl, string name, Tuple<Guid, Guid> wave, string title, string artist)
    {
        object seg = Clone(a, tpl);
        SetStr(seg, "Name", name); SetStr(seg, "__Id", name);
        Set(seg, "Wave", new PointerRef(new EbxImportReference { FileGuid = wave.Item1, ClassGuid = wave.Item2 }));
        Set(seg, "Metadata", new PointerRef(NewMeta(a, ((PointerRef)Get(tpl, "Metadata")).Internal, title, artist)));   // Internal = null, если у образца нет
        return seg;
    }

    // фраза гаража: копия P_Tycho_Easy (Sequential, 1 сегмент, FollowOnPlayable -> петля гаража) со своим сегментом
    static object NewPhrase(EbxAsset a, object tplPhr, string trackName, Tuple<Guid, Guid> wave, string title, string artist, Tuple<Guid, Guid> vsWave = null)
    {
        object tplSeg = FirstSegment(tplPhr);
        object seg = NewSegment(a, tplSeg, "S_GA_" + trackName, wave, title, artist);
        object phr = Clone(a, tplPhr);
        SetStr(phr, "Name", "P_" + trackName); SetStr(phr, "__Id", "P_" + trackName);
        var pp = (IList)Get(phr, "Playables"); pp.Clear(); pp.Add(new PointerRef(seg));
        Set(phr, "Metadata", new PointerRef(NewMeta(a, ((PointerRef)Get(tplPhr, "Metadata")).Internal, title, artist)));
        // своя переходная фраза, как у каждой песни игры: P_VS_<песня> → та же песня по кругу (PlayCount 0). Ее играет VirtualSpace_Outro
        // (SelectionType FollowOnPlayable) — в конце списка гаража (NextPlayable у Play_Garage) и по событию (выезд?). 15.11: вела на петлю Tycho — тишина.
        object tplVs = ((PointerRef)Get(tplPhr, "FollowOnPlayable")).Internal;
        if (tplVs == null) throw new UserError("gameChanged", "no FollowOnPlayable " + GA_PHR);
        // 19.11: вся песня здесь = на выезде она начинается заново (Ваня). Тот же сегмент + RestartIfAlreadyPlaying False (тест v3) — тоже с начала.
        // Поэтому — свой кусок-петля vsWave (Song.vsStart / vsFi / vsFo, Audio.VS_LEN), как у игры; без него — как раньше.
        // 02.12 UNITE: петля выезда НЕ на волне песни гаража (тест 1 так и сделал — на выезде музыка сломалась, потом краш); нет своей — волна петли образца как есть
        var vw = vsWave ?? (unite ? null : wave);
        object vsSeg = Clone(a, FirstSegment(tplVs));   // Metadata у петли игры нет — так и оставляем
        SetStr(vsSeg, "Name", "S_VS_" + trackName); SetStr(vsSeg, "__Id", "S_VS_" + trackName);
        if (vw != null) Set(vsSeg, "Wave", new PointerRef(new EbxImportReference { FileGuid = vw.Item1, ClassGuid = vw.Item2 }));
        object vs = Clone(a, tplVs);
        SetStr(vs, "Name", "P_VS_" + trackName); SetStr(vs, "__Id", "P_VS_" + trackName);
        var vp = (IList)Get(vs, "Playables"); vp.Clear(); vp.Add(new PointerRef(vsSeg));
        Set(phr, "FollowOnPlayable", new PointerRef(vs));
        ((IList)Get(ByName(a, "MusicPhraseData", GA_OUTRO), "Playables")).Add(new PointerRef(vs));
        return phr;
    }

    // ---------- старт гонки (v2, 17.11) ----------
    // PlayRaceIntro (PlayOneAndExit) → фразы вступлений DI_/NI_Intro_<песня> (Sequential: 6 сегментов, у каждого свой ассет звука) → NextPlayable PlayGenericRace.
    // Вступление игры = кусок песни игры: в S_Race та же MusicMetadata (ключи ID_MUSIC_…), что у ее трека в PlayGenericRace — по ней и связь:
    // трек игры выключен → его вступление вон (15.11 Ваня: «на старте гонки вступление игровое… вылазят»). Нет пары — вон, если выключены все треки игры.
    // Свое: 6 ассетов звука (I1..I6 из Audio.Prepare, общие на день и ночь) + фраза-копия образца. Пустой список — вступления игры как были.
    static readonly Dictionary<string, List<object>> introOrig = new Dictionary<string, List<object>>();
    static readonly List<Tuple<string, object, string[]>> introFree = new List<Tuple<string, object, string[]>>();   // UNITE: снятые вступления игры (место, фраза, 6 волн)
    static readonly Queue<string[]> introOwnPool = new Queue<string[]>();   // UNITE: волны для своих вступлений GO
    static readonly HashSet<object> introTaken = new HashSet<object>();      // UNITE: вступления игры, чьи волны заняли наши куски (назад в список не ставить)
    static readonly Dictionary<string, object> uniteIntroOfFirst = new Dictionary<string, object>();
    static Tuple<Guid, Guid> uniteVsLast;

    // проход 1: вступления игры — только у включенных треков игры
    static void IntrosOff(Dictionary<string, EbxAsset> assets, Dictionary<string, List<object>> origItems)
    {
        foreach (var ctx in new[] { "raceDay", "raceNight" })
        {
            var c = CTX.First(x => x.Key == ctx);
            EbxAsset a = assets[c.Asset];
            IList pl = (IList)Get(Phrase(a, INTRO_LIST), "Playables");
            introOrig[ctx] = pl.Cast<object>().ToList();
            Func<object, string> meta = seg => { object m = seg == null ? null : ((PointerRef)Get(seg, "Metadata")).Internal; return m == null ? null : Str(m, "Artist") + "|" + Str(m, "Title"); };
            var gameOn = (IList)Get(Phrase(a, c.List), "Playables");
            var onNames = new HashSet<string>(gameOn.Cast<PointerRef>().Select(p => Str(p.Internal, "Name")));
            bool anyGameOn = origItems[ctx].Any(p => onNames.Contains(Str(((PointerRef)p).Internal, "Name")));
            for (int i = pl.Count - 1; i >= 0; i--)
            {
                object phr = ((PointerRef)pl[i]).Internal; if (phr == null) continue;
                string key = meta(Items(phr).LastOrDefault());
                object track = key == null ? null : origItems[ctx].Select(p => ((PointerRef)p).Internal).FirstOrDefault(t => t != null && meta(t) == key);
                bool keep = track != null ? onNames.Contains(Str(track, "Name")) : anyGameOn;
                if (keep) continue;
                App.Log("intro " + ctx + ": game " + Str(phr, "Name") + " off" + (track == null ? " (no track pair)" : ""));
                pl.RemoveAt(i);
                if (unite)
                {
                    var segs = Items(phr).ToList();
                    var wn = segs.Count == 6 && segs.All(x => x.GetType().Name == "MusicSegmentData") ? segs.Select(WaveName).ToArray() : null;
                    if (wn != null && wn.All(x => x != null)) introFree.Add(Tuple.Create(ctx, phr, wn));
                }
            }
        }
    }

    // UNITE: снятые вступления игры делим так: по одному на день и ночь остаются нетронутыми (если своих вступлений там не будет — вернутся, список не пустой),
    // столько, сколько песен с меткой GO, — на свои вступления, остальные (по 6 волн) — в запас петель выезда, если петель игры не хватает песням гаража
    // UNITE: снятые вступления игры (по 6 волн) делим так (02.12, тест FULL2 — Ваня: «на старте гонки включилась игровая, после пропуска — моя»):
    //   1) петли выезда, если петель игры не хватает песням гаража (без них выезд падал бы на волну гаража — краш теста 1);
    //   2) свои вступления — сначала песни с меткой GO, потом песни гонок без нее: им метка GO ставится сама (Audio.AutoGo — самое громкое место),
    //      чтобы на старте гонки не было ни одного трека игры (у вступления игры кусок S_Race — песня игры на всю гонку);
    //   3) свои вступлений не будет вовсе — по одному вступлению игры на день и ночь не трогаем (вернутся, список не пустой).
    static void UniteVsFromIntros(List<Song> songs, List<string> encDirs)
    {
        // день и ночь — поочередно
        var fd = introFree.Where(x => x.Item1 == "raceDay").ToList(); var fn = introFree.Where(x => x.Item1 == "raceNight").ToList();
        var free = new List<Tuple<string, object, string[]>>();
        for (int i = 0; i < Math.Max(fd.Count, fn.Count); i++) { if (i < fd.Count) free.Add(fd[i]); if (i < fn.Count) free.Add(fn[i]); }
        var want = Enumerable.Range(0, songs.Count).Where(i => songs[i].raceDay || songs[i].raceNight).OrderBy(i => songs[i].Intro() ? 0 : 1).ThenBy(i => i).ToList();
        int keep = want.Count == 0 ? Math.Min(2, free.Count) : 0;
        int ownMin = Math.Min(want.Count, Math.Min(2, free.Count));                     // хоть одно-два своих вступления — важнее петли выезда
        int vsNeed = songs.Where((x, i) => x.VsPiece() && File.Exists(Path.Combine(encDirs[i], "V.sps"))).Count() - vsPool.Count;
        int vsSext = Math.Max(0, Math.Min((Math.Max(0, vsNeed) + 5) / 6, free.Count - ownMin - keep));
        int added = 0;
        foreach (var x in free.Take(vsSext)) { introTaken.Add(x.Item2); foreach (string w in x.Item3) vsPool.Enqueue(w); added += x.Item3.Length; }
        var rest = free.Skip(vsSext).ToList();
        int own = Math.Min(want.Count, rest.Count - keep), auto = 0;
        for (int j = 0; j < own; j++)
        {
            introOwnPool.Enqueue(rest[j].Item3); uniteIntroOfFirst[rest[j].Item3[0]] = rest[j].Item2;
            var s = songs[want[j]];
            if (!s.Intro())
            {
                double go = Audio.AutoGo(s);
                if (go <= 0) { App.Log("UNITE: auto GO impossible for " + Clean(s.title) + " (too short)"); continue; }
                s.drop = go; auto++;
                Audio.Prepare(s, piece => Say("STEP encode " + (want[j] + 1) + "/" + songs.Count + " · " + Clean(s.title) + " · " + piece));   // куски I1..I6 под новую метку
                App.Log("UNITE: auto GO " + Clean(s.artist) + " - " + Clean(s.title) + ": " + go.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s");
            }
        }
        App.Log("UNITE: game intros free " + introFree.Count + " -> exit loops " + vsSext + " (+" + added + " waves, pool " + vsPool.Count + "), own intros " + own + " (auto GO " + auto + "), kept " + keep);
    }

    static void Intros(Dictionary<string, EbxAsset> assets, List<Song> songs, List<string> encDirs, Dictionary<string, bool[]> choice, Dictionary<string, List<object>> origItems)
    {
        var waves = new Dictionary<int, Tuple<Guid, Guid>[]>();
        var orig = introOrig;
        var taken = new HashSet<object>(introTaken);
        // проход 2: свои вступления — у песен с меткой GO
        foreach (var ctx in new[] { "raceDay", "raceNight" })
        {
            var c = CTX.First(x => x.Key == ctx);
            EbxAsset a = assets[c.Asset];
            object tpl = Phrase(a, INTRO_TPL[ctx]);
            IList pl = (IList)Get(Phrase(a, INTRO_LIST), "Playables");
            int own = 0;
            for (int i = 0; i < songs.Count; i++)
            {
                var s = songs[i]; bool[] fl = s.Flags();
                if (!s.Intro() || !fl[Array.IndexOf(Song.Ctx, ctx)]) continue;
                Tuple<Guid, Guid>[] w;
                if (!waves.TryGetValue(i, out w))
                {
                    string[] slot = null;
                    if (unite)
                    {
                        if (introOwnPool.Count == 0) { App.Log("intro " + ctx + ": UNITE - no free game intro for " + s.trackName + ", own intro skipped"); continue; }
                        slot = introOwnPool.Dequeue(); taken.Add(uniteIntroOfFirst[slot[0]]);
                    }
                    w = new Tuple<Guid, Guid>[6];
                    for (int k = 0; k < 6; k++)
                    {
                        byte[] piece = File.ReadAllBytes(Path.Combine(encDirs[i], "I" + (k + 1) + ".sps"));
                        w[k] = unite ? ReplaceWave(slot[k], piece) : AddWave(s.trackName + "_Intro_" + Audio.I_PARTS[k], piece);
                    }
                    waves[i] = w;
                }
                string title = Game(Music.Cut(Clean(s.title), Music.MaxTitle)), artist = Game(Music.Cut(Clean(s.artist), Music.MaxArtist));
                if (title == "") title = "Track " + (i + 1);
                pl.Add(new PointerRef(NewIntro(a, tpl, (ctx == "raceDay" ? "DI" : "NI") + "_Intro_" + s.trackName, w, title, artist, "S_" + s.trackName)));
                foreach (var x in w) a.AddDependency(x.Item1);
                if (unite && !ownIntros.Any(o => o.Item1 == w)) ownIntros.Add(Tuple.Create(w, title, artist));
                own++;
            }
            if (pl.Count == 0)
            {
                // UNITE: вступление, чьи волны заняли наши куски, назад не ставим (иначе под названием игры заиграло бы наше)
                foreach (object x in orig[ctx]) if (!taken.Contains(((PointerRef)x).Internal)) pl.Add(x);
                if (pl.Count == 0) foreach (object x in orig[ctx]) pl.Add(x);
                App.Log("intro " + ctx + ": empty - game intros restored (" + pl.Count + ")");
            }
            App.Log("intro " + ctx + ": " + orig[ctx].Count + " game -> " + pl.Count + " (own " + own + ")");
        }
        if (unite) UniteStoryRaces(assets);
    }

    // UNITE (02.12): сюжетные гонки с кинематографическим стартом играют свои списки — PlayRaceIntroCinematicNarrativeLoop (петля на время ролика, …_NC_Loop)
    // → PlayRaceCinematicNarrative (отсчет …_Countdown_NC + гонка …_Race_NC) → PlayGenericRace. Там только волны игры — ставим наши вступления:
    // петля ролика — кусок «гонка» одной нашей песни, отсчет и гонка — куски другой (соседние фразы — разные песни: не одна волна два раза подряд).
    static readonly List<Tuple<Tuple<Guid, Guid>[], string, string>> ownIntros = new List<Tuple<Tuple<Guid, Guid>[], string, string>>();
    static void UniteStoryRaces(Dictionary<string, EbxAsset> assets)
    {
        if (ownIntros.Count == 0) { App.Log("UNITE: story races keep game music (no own intros)"); return; }
        int n = ownIntros.Count;
        foreach (var ctx in new[] { "raceDay", "raceNight" })
        {
            EbxAsset a = assets[CTX.First(x => x.Key == ctx).Asset];
            int k = 0, segs = 0;
            foreach (string ln in new[] { "PlayRaceCinematicNarrative", "PlayRaceIntroCinematicNarrativeLoop" })
            {
                object list = a.Objects.FirstOrDefault(x => x.GetType().Name == "MusicPhraseData" && Str(x, "Name") == ln);
                if (list == null) { App.Log("UNITE story " + ctx + ": no " + ln); continue; }
                bool loop = ln.EndsWith("Loop");
                int j = 0;
                foreach (object phr in Items(list).ToList())
                {
                    var o = ownIntros[(j + (loop ? 1 : 0)) % n]; j++;
                    var ss = (phr.GetType().Name == "MusicPhraseData" ? Items(phr) : new[] { phr }).Where(x => x.GetType().Name == "MusicSegmentData").ToList();
                    for (int q = 0; q < ss.Count; q++)
                    {
                        // отсчет — кусок «отсчет», остальное (гонка, петля ролика) — кусок «гонка» (песня от метки GO)
                        bool count = !loop && ss.Count >= 2 && q < ss.Count - 1;
                        var w = o.Item1[count ? 4 : 5];
                        Set(ss[q], "Wave", new PointerRef(new EbxImportReference { FileGuid = w.Item1, ClassGuid = w.Item2 }));
                        a.AddDependency(w.Item1);
                        var mp = ss[q].GetType().GetProperty("Metadata");
                        if (!count && mp != null && ((PointerRef)mp.GetValue(ss[q])).Internal != null) Set(ss[q], "Metadata", new PointerRef(NewMeta(a, ((PointerRef)mp.GetValue(ss[q])).Internal, o.Item2, o.Item3)));
                        segs++;
                    }
                    k++;
                }
            }
            App.Log("UNITE story " + ctx + ": " + k + " phrases, " + segs + " segments -> own intros (" + n + ")");
        }
    }

    // ---------- 02.12 FULL3: «музыка везде» в режиме UNITE (разбор — outputs/nfs-heat/unite-1.0.6/vezde/r1..r5, сделанное — vezde/i1-programma/OTCHET.md) ----------
    // Все четыре места — 0 чужих слотов: только Modify EBX, которые 1.0.6.x пишет (бандлы gamelogic/music и robotoprogression суперабандла mainlevel, Patch-TOC).
    // Меню и катсцены — не трогаем (ждут Ваню). Обычный режим (форк) сюда не заходит.
    static readonly Dictionary<int, Tuple<Guid, Guid>> uniteSongWave = new Dictionary<int, Tuple<Guid, Guid>>();       // песня -> ее волна (GUID файла, GUID корня)
    static readonly Dictionary<int, Tuple<string, string>> uniteSongName = new Dictionary<int, Tuple<string, string>>(); // песня -> (название, артист) как в игре
    static readonly Dictionary<string, byte[]> uniteRaw = new Dictionary<string, byte[]>();   // EBX, которые идут в мод сырыми байтами (Fbmod.ToV5), не писателем Frosty
    static readonly List<string> uniteWhere = new List<string>();                             // для описания мода
    const string MUSIC_CONTROL = "audio/music/music_control";
    const string MISSION_SIL = "audio/music/musicsilencestereo0point5sstreamed";              // тишина 0,5 с — ее же играет глава 3 (бандл robotoprogression, как главы)
    const string ELDIABLO = "audio/music/roboto/playlist/nc_machinegunkelly_eldiablo";
    static readonly Guid RACE_PLAYOUTRO = new Guid("e45ab31b-49eb-4c9e-9a58-df4ba8999f7f");  // MusicEventData Race_PlayOutro в roboto_raceinterface (NameHash 376156376)

    static void UniteEverywhere(Dictionary<string, EbxAsset> assets, List<Song> songs, List<string> songWaves)
    {
        // каждое место само по себе: не вышло (игра изменилась) — в логе, остальное собирается как было
        try { UnitePursuit(); } catch (Exception e) { App.Log("UNITE pursuit: skipped - " + e); }
        try { UniteFirstNight(assets[FREEDRIVE], songs, songWaves); } catch (Exception e) { App.Log("UNITE first night: skipped - " + e); }
        try { UniteRaceOutro(assets[RACEDAY]); } catch (Exception e) { App.Log("UNITE race outro: skipped - " + e); }
        try { UniteMissions(songWaves); } catch (Exception e) { App.Log("UNITE missions: skipped - " + e); }
    }

    // Погони (R1, вариант «г»): режим погони не включается — песня города (песни человека) играет сквозь погоню; ассеты погони (их правит UNITE) не трогаем.
    // music_control, Math[51] = ifb(MusicVolumePursuits > 0, true, false) — флаг «можно режим погони» (модератор, приоритет 7, и он же глушит город через Or[87]).
    // Правка: ConstB true (Param1 = 1) -> 0 = всегда false — то же, что ползунок «музыка в погонях» = 0. Только байтами по оригиналу EBX игры: писатель Frosty
    // у некоторых типов переставляет поля (краш микшера 19.11), а music_control — большой blueprint. Блок 7 инструкций ищем по содержимому, меняем ровно 1 байт.
    // Инструкция MathEntityInstruction в EBX = 16 байт: Param2, Result, Param1, Code (int32 LE) — сверено с дампом (vezde/r1-pogoni/skripty/vorota_pogoni.py).
    static void UnitePursuit()
    {
        EbxAssetEntry e = am.GetEbxEntry(MUSIC_CONTROL);
        if (e == null) { App.Log("UNITE pursuit: no " + MUSIC_CONTROL + " - pursuit music stays"); return; }
        byte[] orig; using (Stream s = am.GetEbxStream(e)) using (var m = new MemoryStream()) { s.CopyTo(m); orig = m.ToArray(); }
        // (Param1, Code, Param2, Result): InputF PursuitMusicVolume, ConstF 0, GreaterF, ConstB true (правим), ConstB false, Func ifb, Return
        int[][] want = { new[] { -1409499616, 5, 0, 0 }, new[] { 0, 2, 0, 1 }, new[] { 0, 13, 1, 0 }, new[] { 1, 0, 0, 1 }, new[] { 0, 0, 0, 2 }, new[] { 193418248, 67, 0, 0 }, new[] { 1, 68, 0, 0 } };
        Func<int, int[]> ins = o => new[] { BitConverter.ToInt32(orig, o + 8), BitConverter.ToInt32(orig, o + 12), BitConverter.ToInt32(orig, o), BitConverter.ToInt32(orig, o + 4) };
        var hits = new List<int>();
        for (int st = 0; st + 16 * want.Length <= orig.Length; st++)
        {
            if (BitConverter.ToInt32(orig, st + 8) != want[0][0]) continue;
            bool ok = true;
            for (int k = 0; k < want.Length && ok; k++) ok = ins(st + 16 * k).SequenceEqual(want[k]);
            if (ok) hits.Add(st);
        }
        if (hits.Count != 1) { App.Log("UNITE pursuit: Math gate found " + hits.Count + " times (need 1) - game changed? pursuit music stays"); return; }
        int off = hits[0] + 16 * 3 + 8;
        byte[] nb = (byte[])orig.Clone();
        Array.Copy(BitConverter.GetBytes(0), 0, nb, off, 4);
        int diff = 0; for (int i = 0; i < nb.Length; i++) if (nb[i] != orig[i]) diff++;
        if (diff != 1) { App.Log("UNITE pursuit: " + diff + " bytes differ (need 1) - skipped"); return; }
        uniteRaw[MUSIC_CONTROL] = nb;
        am.ModifyEbx(MUSIC_CONTROL, am.GetEbx(e));   // запись в моде (имя, бандл) пишет Frosty, ее данные Fbmod.ToV5 заменит байтами nb
        uniteWhere.Add("pursuits (city songs play through)");
        App.Log("UNITE pursuit: music_control Math gate at byte " + hits[0] + ", ConstB true -> false at byte " + off + " (1 of " + nb.Length + " bytes, raw) - pursuit no longer takes over, city songs play through");
    }

    // Первая ночь сюжета (R3 / R2): миссия chapter1_firstnight_alldrive шлет PlayFirstNight -> фраза FirstNight города: сегмент MGK «El Diablo» на своей волне
    // …_eldiablo_firstnight (звук = обычная El Diablo), дальше NextPlayable -> Night. Сегмент -> волна песни человека: обычной El Diablo, если ее заняла его песня,
    // иначе первая его песня города ночью. Название на плашке — его (у игры у этого сегмента названия нет). 0 слотов.
    static void UniteFirstNight(EbxAsset fd, List<Song> songs, List<string> songWaves)
    {
        object phr = fd.Objects.FirstOrDefault(x => x.GetType().Name == "MusicPhraseData" && Str(x, "Name") == "FirstNight");
        if (phr == null) { App.Log("UNITE first night: no phrase FirstNight - skipped"); return; }
        int pick = songWaves.IndexOf(ELDIABLO); bool ed = pick >= 0 && uniteSongWave.ContainsKey(pick);
        if (!ed) { pick = -1; for (int i = 0; i < songs.Count && pick < 0; i++) if (songs[i].cityNight && uniteSongWave.ContainsKey(i)) pick = i; }
        if (pick < 0) { App.Log("UNITE first night: no own night song - game music (MGK El Diablo) stays"); return; }
        var w = uniteSongWave[pick]; var nm = uniteSongName[pick];
        int n = 0;
        foreach (object seg in Items(phr).Where(x => x.GetType().Name == "MusicSegmentData").ToList())
        {
            string old = Str(seg, "Name");
            Set(seg, "Wave", new PointerRef(new EbxImportReference { FileGuid = w.Item1, ClassGuid = w.Item2 }));
            Set(seg, "Metadata", new PointerRef(NewMeta(fd, ((PointerRef)Get(seg, "Metadata")).Internal, nm.Item1, nm.Item2)));
            App.Log("UNITE first night: " + old + " -> song " + (pick + 1) + " (" + nm.Item2 + " - " + nm.Item1 + (ed ? ", El Diablo wave" : ", first own night song") + "), then Night list");
            n++;
        }
        if (n == 0) { App.Log("UNITE first night: FirstNight has no segments - skipped"); return; }
        fd.AddDependency(w.Item1);
        uniteWhere.Add("story first night");
    }

    // Финиш днем (R3, вариант A): селектор Race_PlayOutro (raceday) -> PlayRaceOutroIsDay (тема игры 92 BPM, вход + петля + выход x3).
    // Цель -> PlayGenericRace (RestartIfAlreadyPlaying = False): песня человека из гонки играет дальше. 0 слотов. Ночью у игры на финише тишина — не трогаем.
    static void UniteRaceOutro(EbxAsset rd)
    {
        object outro = rd.Objects.FirstOrDefault(x => x.GetType().Name == "MusicPhraseData" && Str(x, "Name") == "PlayRaceOutroIsDay");
        object gen = rd.Objects.FirstOrDefault(x => x.GetType().Name == "MusicPhraseData" && Str(x, "Name") == INTRO_GEN);
        if (outro == null || gen == null) { App.Log("UNITE race outro: no PlayRaceOutroIsDay / " + INTRO_GEN + " - skipped"); return; }
        int n = 0;
        foreach (object sel in rd.Objects.Where(x => x.GetType().Name == "MusicSelector").ToList())
        {
            var ev = (PointerRef)Get(sel, "Event");
            if (ev.Type != PointerRefType.External || ev.External.ClassGuid != RACE_PLAYOUTRO) continue;
            object tgt = ((PointerRef)Get(sel, "SelectorTarget")).Internal;
            if (tgt == null || ((PointerRef)Get(tgt, "Target")).Internal != outro) continue;
            Set(tgt, "Target", new PointerRef(gen)); n++;
        }
        App.Log("UNITE race outro: day finish (Race_PlayOutro) " + n + " target(s) PlayRaceOutroIsDay -> " + INTRO_GEN + " - own race song plays on" + (n == 0 ? " - NOT FOUND, game finish theme stays" : ""));
        if (n > 0) uniteWhere.Add("day race finish");
    }

    // Миссии сюжета (R2, вариант A): 5 ассетов глав roboto_music_narrativecampaign_chapter0..4 (их EBX 1.0.6.x правит; звук волн миссий — в Data-TOC, его не заменить).
    // Сегменты -> волны песен человека, уже поставленные режимом (волны города: они в бандле robotoprogression, как главы; песен города нет — любые его):
    //   песня — петля в езде (PlayCount 0) и отдельный кусок без петли рядом (сцена / заезд: WayneIntro, OffroadIntro, MeetRoshni, Takedown, Upload_Intro);
    //   тишина 0,5 с — входы (LeadIn и кусок перед петлей в той же фразе), выходы (LeadOut, кусок после петли), провалы, финал пролога;
    //   оверлеи (переходы-«вжухи», стингеры провала, райзер пролога) — тоже тишина. Тишина игры остается тишиной. Волны / RES / чанки миссий не трогаем.
    // Песни — по кругу через все главы: соседние петли одной миссии — разные песни (у сегментов RestartIfAlreadyPlaying = True), пока песен хватает; одна песня — везде она.
    // Усиление фраз с песнями (+1…+6 дБ у игры) -> 0, иначе песня громче, чем в городе. Новых объектов нет. 0 слотов.
    class RefEq : IEqualityComparer<object>
    {
        public new bool Equals(object x, object y) { return ReferenceEquals(x, y); }
        public int GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
    }
    static Dictionary<Guid, string> missionWaves;
    static string MissionWaveName(Guid fg)
    {
        if (missionWaves == null)
        {
            missionWaves = new Dictionary<Guid, string>();
            foreach (EbxAssetEntry ae in am.EnumerateEbx().Where(x => x.Name.StartsWith("audio/music/roboto_missions/") || x.Name.StartsWith("audio/music/musicsilence") || x.Name.StartsWith("audio/music/roboto/risers/")).ToList())
                try { missionWaves[am.GetEbx(ae).FileGuid] = ae.Name; } catch { }
        }
        string n; return missionWaves.TryGetValue(fg, out n) ? n : null;
    }
    static bool MissionSong(object seg, List<Tuple<object, List<object>, int>> ctx)
    {
        if (Convert.ToInt64(Get(seg, "PlayCount")) == 0) return true;   // петля в езде
        string n = Str(seg, "Name").ToLowerInvariant();
        foreach (string w in new[] { "leadin", "leadout", "fail", "finale", "silence" }) if (n.Contains(w)) return false;
        if (ctx != null)
            foreach (var c in ctx)
            {
                if (!Str(c.Item1, "SelectionType").Contains("Sequential")) continue;
                for (int q = 0; q < c.Item2.Count; q++)   // в той же фразе есть петля — кусок перед ней (вход) или после (выход)
                    if (q != c.Item3 && c.Item2[q].GetType().Name == "MusicSegmentData" && Convert.ToInt64(Get(c.Item2[q], "PlayCount")) == 0) return false;
            }
        return true;   // отдельный кусок (сцена / заезд)
    }
    static void UniteMissions(List<string> songWaves)
    {
        var all = uniteSongWave.Keys.OrderBy(i => i).ToList();
        var city = all.Where(i => { var e = am.GetEbxEntry(songWaves[i]); return e != null && e.Bundles.Any(b => am.GetBundleEntry(b).Name.ToLowerInvariant().Contains("robotoprogression")); }).ToList();
        var pool = city.Count > 0 ? city : all;
        if (pool.Count == 0) { App.Log("UNITE missions: no own songs - mission music stays"); return; }
        App.Log("UNITE missions: " + pool.Count + " own songs in turn (" + (city.Count > 0 ? "city waves" : "no city songs - any own waves") + ")");
        EbxAssetEntry se = am.GetEbxEntry(MISSION_SIL);
        if (se == null) { App.Log("UNITE missions: no " + MISSION_SIL + " - mission music stays"); return; }
        EbxAsset sil = am.GetEbx(se);
        Func<PointerRef> silRef = () => new PointerRef(new EbxImportReference { FileGuid = sil.FileGuid, ClassGuid = sil.RootInstanceGuid });
        int k = 0, chDone = 0, songsAll = 0;
        for (int ch = 0; ch <= 4; ch++)
        {
            string name = "audio/music/roboto_missions/roboto_music_narrativecampaign_chapter" + ch;
            EbxAssetEntry ce = am.GetEbxEntry(name);
            if (ce == null) { App.Log("UNITE missions: no " + name + " - skipped"); continue; }
            EbxAsset a = am.GetEbx(ce);
            var where = new Dictionary<object, List<Tuple<object, List<object>, int>>>(new RefEq());   // сегмент -> (фраза, ее список, место)
            foreach (object p in a.Objects.Where(x => x.GetType().Name == "MusicPhraseData").ToList())
            {
                var items = Items(p).ToList();
                for (int q = 0; q < items.Count; q++)
                {
                    List<Tuple<object, List<object>, int>> l;
                    if (!where.TryGetValue(items[q], out l)) where[items[q]] = l = new List<Tuple<object, List<object>, int>>();
                    l.Add(Tuple.Create(p, items, q));
                }
            }
            int nSong = 0, nSil = 0, nOv = 0;
            var gained = new HashSet<object>(new RefEq());
            foreach (object seg in a.Objects.Where(x => x.GetType().Name == "MusicSegmentData").ToList())
            {
                var wr = (PointerRef)Get(seg, "Wave");
                if (wr.Type != PointerRefType.External) continue;
                string wn = MissionWaveName(wr.External.FileGuid) ?? wr.External.FileGuid.ToString();
                if (wn.Contains("silence")) continue;   // тишина игры
                List<Tuple<object, List<object>, int>> ctx; where.TryGetValue(seg, out ctx);
                string sn = Str(seg, "Name"), wshort = wn.Substring(wn.LastIndexOf('/') + 1);
                if (MissionSong(seg, ctx))
                {
                    int i = pool[k++ % pool.Count]; var w = uniteSongWave[i];
                    Set(seg, "Wave", new PointerRef(new EbxImportReference { FileGuid = w.Item1, ClassGuid = w.Item2 }));
                    a.AddDependency(w.Item1);
                    nSong++;
                    App.Log("UNITE missions ch" + ch + ": " + sn + " (" + wshort + ", play " + Get(seg, "PlayCount") + ") -> song " + (i + 1) + " (" + uniteSongName[i].Item2 + " - " + uniteSongName[i].Item1 + ")");
                    if (ctx != null)
                        foreach (var c in ctx)
                        {
                            var gp = c.Item1.GetType().GetProperty("Gain");
                            if (gp == null || Convert.ToDouble(gp.GetValue(c.Item1)) <= 0 || !gained.Add(c.Item1)) continue;
                            App.Log("UNITE missions ch" + ch + ": phrase " + Str(c.Item1, "Name") + " gain " + gp.GetValue(c.Item1) + " -> 0");
                            gp.SetValue(c.Item1, Convert.ChangeType(0, gp.PropertyType));
                        }
                }
                else
                {
                    Set(seg, "Wave", silRef()); nSil++;
                    App.Log("UNITE missions ch" + ch + ": " + sn + " (" + wshort + ") -> silence 0.5 s");
                }
            }
            foreach (object ov in a.Objects.Where(x => x.GetType().Name == "MusicOverlayData").ToList())
            {
                var vars = (IList)Get(ov, "Variations");   // элементы — struct: копию правим и кладем назад
                for (int q = 0; q < vars.Count; q++)
                {
                    object v = vars[q]; var wp = v.GetType().GetProperty("Wave");
                    if (wp == null || ((PointerRef)wp.GetValue(v)).Type != PointerRefType.External) continue;
                    wp.SetValue(v, silRef()); vars[q] = v; nOv++;
                }
            }
            if (nSil + nOv > 0) a.AddDependency(sil.FileGuid);
            if (nSong + nSil + nOv == 0) { App.Log("UNITE missions ch" + ch + ": nothing to change"); continue; }
            am.ModifyEbx(name, a);
            chDone++; songsAll += nSong;
            App.Log("UNITE missions ch" + ch + ": " + nSong + " segments -> own songs, " + nSil + " -> silence, " + nOv + " overlay waves -> silence, " + gained.Count + " phrase gains -> 0");
        }
        if (chDone > 0) uniteWhere.Add("story missions");
        App.Log("UNITE missions: " + chDone + " chapters, " + songsAll + " segments on own songs");
    }

    // Громкость музыки на заставке старта (17.11, тест 3): заставка звучит «из колонок события» — группа микшера Event_Speakers
    // (Music < Music_Speakers), в базовом миксе cortexshared/audio/mixers/mixer_music −22 дБ; в гонке музыка идет напрямую (Event_Music −7).
    // Замер по видео теста 1: на заставке музыка на 13-15 дБ тише, чем в гонке (так же и у вступлений игры). db — новое значение группы.
    const string MIX_MUSIC = "cortexshared/audio/mixers/mixer_music";
    static readonly Guid EVENT_SPEAKERS = new Guid("d6e7936c-9a23-4494-bf29-0200854fb5bc");   // MixGroup Event_Speakers в mixersystem_nfs20
    static void SpeakersDb(double db)
    {
        EbxAssetEntry e = am.GetEbxEntry(MIX_MUSIC);
        if (e == null) throw new UserError("gameChanged", "no " + MIX_MUSIC);
        EbxAsset a = am.GetEbx(e);
        int n = 0;
        foreach (object pr in a.Objects.Where(x => x.GetType().Name == "MixerPreset"))
            foreach (object g in (IList)Get(pr, "Groups"))
            {
                var r = (PointerRef)Get(g, "Group");
                if (r.Type != PointerRefType.External || r.External.ClassGuid != EVENT_SPEAKERS) continue;
                var props = (IList)Get(g, "Properties");   // список — ссылка, общая с оригиналом (элементы — struct: копию правим и кладем назад)
                for (int k = 0; k < props.Count; k++)
                {
                    object p = props[k];
                    if (Convert.ToInt32(Get(p, "Property")) != 0) continue;
                    var vp = p.GetType().GetProperty("Value");
                    App.Log("mixer Event_Speakers: " + vp.GetValue(p) + " -> " + db);
                    vp.SetValue(p, Convert.ChangeType(db, vp.PropertyType)); props[k] = p; n++;
                }
            }
        if (n == 0) throw new UserError("gameChanged", "no Event_Speakers in " + MIX_MUSIC);
        am.ModifyEbx(MIX_MUSIC, a);
    }

    // фраза вступления: копия образца (Sequential, NextPlayable → PlayGenericRace этого же ассета) + 6 своих сегментов-копий образца
    static object NewIntro(EbxAsset a, object tplPhr, string name, Tuple<Guid, Guid>[] w, string title, string artist, string equiv)
    {
        var tplSegs = Items(tplPhr).ToList();
        if (tplSegs.Count != 6 || tplSegs.Any(x => x.GetType().Name != "MusicSegmentData")) throw new UserError("gameChanged", "intro layout " + Str(tplPhr, "Name"));
        object phr = Clone(a, tplPhr);
        SetStr(phr, "Name", name); SetStr(phr, "__Id", name);
        var pp = (IList)Get(phr, "Playables"); pp.Clear();
        for (int k = 0; k < 6; k++)
        {
            object seg = Clone(a, tplSegs[k]);
            string sn = name + "_" + Audio.I_PARTS[k];
            SetStr(seg, "Name", sn); SetStr(seg, "__Id", sn);
            Set(seg, "Wave", new PointerRef(new EbxImportReference { FileGuid = w[k].Item1, ClassGuid = w[k].Item2 }));
            // название — только у Race (как у игры: у кадров и отсчета MusicMetadata пустая, общая)
            if (k == 5) Set(seg, "Metadata", new PointerRef(NewMeta(a, ((PointerRef)Get(tplSegs[k], "Metadata")).Internal, title, artist)));
            pp.Add(new PointerRef(seg));
        }
        Set(phr, "Metadata", new PointerRef(NewMeta(a, ((PointerRef)Get(tplPhr, "Metadata")).Internal, title, artist)));
        // у игры (19 из 21) — сегмент этой же песни в PlayGenericRace (вступление = «сыграли трек» для выбора), у 2 — сама фраза
        object eq = a.Objects.FirstOrDefault(x => x.GetType().Name == "MusicSegmentData" && Str(x, "Name") == equiv);
        Set(phr, "EquivalentPlayableForSelection", new PointerRef(eq ?? phr));
        return phr;
    }

    // Ана и диктор меню (15.11, своя правка из файлов игры — мод 810 не берем): в таблице фраз <набор>_<язык> каждая фраза (NewWave) →
    // silence_100ms этого языка и набора. Все 8 языков игры. Нет таблицы / тишины у языка — пропуск; нет ни одной — gameChanged.
    // Наборы (18.11 Ваня: «Ану не замутить в катсценах, а только после выезда с гаража… всю [болтовню], что после гаража»):
    //   onboarding — обучение: выезд 1-й ночи, итоги ночи, звонок CEP, свап мотора, диктор меню / доступности (26 фраз в en);
    //   narrative  — вся болтовня в езде: звонки / callbanter, по пути на миссию, гонки / дрифт / погони, подсказки (1423 фразы в en).
    // НЕ трогаем: катсцены (audio/cinematics/audioassets/<сцена>/…_dx_m|_dx_f — свой звук) и полицейское радио (audio/vo/cops).
    // Таблица и тишина лежат в одном бандле loadvoiceover_<язык> (heat-reader bundles, 18.11). Сообщения фраз (EventStartVO, PursuitRadioOn/Off)
    // стоят в процентах длины — с тишиной срабатывают сразу.
    static readonly string[] VO_LANGS = { "en", "ru", "de", "fr", "es", "it", "pl", "jp" };
    static readonly string[] VO_SETS = { "onboarding", "narrative" };
    static int MuteVo(string[] langList, string[] sets)   // 02.12: языки / наборы — параметры (UNITE глушит только narrative языков, чьи чанки заняли песни)
    {
        int langs = 0;
        foreach (string l in langList)
        {
            int done = 0;
            foreach (string set in sets)
            {
                string tn = "audio/vo/" + set + "/ctxtfiles/" + l + "/" + set + "_" + l, sn = "audio/vo/" + set + "/content/" + l + "/silence_100ms";
                EbxAssetEntry te = am.GetEbxEntry(tn), se = am.GetEbxEntry(sn);
                if (te == null || se == null) { App.Log("muteVo " + set + " " + l + ": no " + (te == null ? tn : sn)); continue; }
                EbxAsset sil = am.GetEbx(se), t = am.GetEbx(te);
                int n = 0;
                foreach (object o in t.Objects)
                {
                    var p = o.GetType().GetProperty("NewWave");
                    if (p == null || p.PropertyType != typeof(PointerRef)) continue;
                    p.SetValue(o, new PointerRef(new EbxImportReference { FileGuid = sil.FileGuid, ClassGuid = sil.RootInstanceGuid }));
                    n++;
                }
                if (n == 0) { App.Log("muteVo " + set + " " + l + ": no phrases"); continue; }
                t.AddDependency(sil.FileGuid);
                am.ModifyEbx(tn, t);
                done++;
                App.Log("muteVo " + set + " " + l + ": " + n + " phrases -> silence_100ms");
            }
            if (done > 0) langs++;
        }
        if (langs == 0) throw new UserError("gameChanged", "no onboarding VO");
        return langs;
    }

    static object NewMeta(EbxAsset a, object tpl, string title, string artist)
    {
        if (tpl == null) tpl = a.Objects.FirstOrDefault(x => x.GetType().Name == "MusicMetadata");   // у образца нет названия — любое из этого ассета
        if (tpl == null) throw new UserError("gameChanged", "no MusicMetadata");
        object m = Clone(a, tpl);
        SetStr(m, "Title", title); SetStr(m, "Artist", artist); SetStr(m, "Album", "");
        return m;
    }

    // копия объекта EBX в том же ассете: поля как у образца (списки — свои), новый GUID экземпляра
    static object Clone(EbxAsset a, object src)
    {
        Type t = src.GetType();
        object o = Activator.CreateInstance(t);
        foreach (var p in t.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (!p.CanRead || !p.CanWrite || p.GetIndexParameters().Length > 0 || p.Name == "__InstanceGuid") continue;
            object v = p.GetValue(src);
            var l = v as IList;
            if (l != null) { var nl = (IList)Activator.CreateInstance(p.PropertyType); foreach (object x in l) nl.Add(x); v = nl; }
            p.SetValue(o, v);
        }
        ((dynamic)o).SetInstanceGuid(new AssetClassGuid(Utils.GenerateDeterministicGuid(a.Objects, t, a.FileGuid), -1));
        a.AddObject(o);
        return o;
    }

    static object Phrase(EbxAsset a, string name) { return ByName(a, "MusicPhraseData", name); }
    static IEnumerable<object> Items(object phrase) { return ((IList)Get(phrase, "Playables")).Cast<PointerRef>().Select(p => p.Internal).Where(x => x != null); }
    static object FirstSegment(object phrase) { return Items(phrase).FirstOrDefault(x => x.GetType().Name == "MusicSegmentData"); }
    static object ByName(EbxAsset a, string type, string name)
    {
        object o = a.Objects.FirstOrDefault(x => x.GetType().Name == type && Str(x, "Name") == name);
        if (o == null) throw new UserError("gameChanged", type + " " + name);
        return o;
    }

    // 24.11 (песочница Unbound 1.0.6): эмодзи 🔥 = суррогатная пара — Frosty NativeWriter.WriteString пишет по символу и падал на всей сборке; выкидываем (на плашке игры их и так нет — Game())
    static string Clean(string s) { s = new string((s ?? "").Where(c => !char.IsSurrogate(c)).ToArray()).Replace('\r', ' ').Replace('\n', ' ').Trim(); return s.Length > 80 ? s.Substring(0, 80) : s; }

    // Текст для игры — только ASCII (как в Unbound: кириллицу шрифт игры не показывает). Кириллица → латиница (укр. транслит),
    // буквы с диакритикой → без нее (ë → e, ł → l), остальное (эмодзи, †) — выкинуть. В программе и в song.json имена — как есть.
    static readonly Dictionary<char, string> Tr = new Dictionary<char, string> {
        {'а',"a"},{'б',"b"},{'в',"v"},{'г',"h"},{'ґ',"g"},{'д',"d"},{'е',"e"},{'є',"ye"},{'ж',"zh"},{'з',"z"},{'и',"y"},{'і',"i"},
        {'ї',"yi"},{'й',"y"},{'к',"k"},{'л',"l"},{'м',"m"},{'н',"n"},{'о',"o"},{'п',"p"},{'р',"r"},{'с',"s"},{'т',"t"},{'у',"u"},
        {'ф',"f"},{'х',"kh"},{'ц',"ts"},{'ч',"ch"},{'ш',"sh"},{'щ',"shch"},{'ь',""},{'ю',"yu"},{'я',"ya"},{'ы',"y"},{'э',"e"},
        {'ё',"yo"},{'ъ',""},{'ł',"l"},{'ß',"ss"},{'æ',"ae"},{'ø',"o"},{'đ',"d"},{'œ',"oe"},{'þ',"th"} };
    static string Game(string s)
    {
        s = s ?? "";
        var a = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i]; string t;
            if (!Tr.TryGetValue(char.ToLowerInvariant(c), out t)) { a.Append(c); continue; }
            if (char.IsUpper(c) && t.Length > 0)    // «Щ» в «ЩЕ» → SHCH, в «Ще» → Shch
                t = (i + 1 < s.Length && char.IsUpper(s[i + 1])) || (i > 0 && char.IsUpper(s[i - 1])) ? t.ToUpperInvariant() : char.ToUpperInvariant(t[0]) + t.Substring(1);
            a.Append(t);
        }
        var b = new StringBuilder();
        foreach (char c in a.ToString().Normalize(NormalizationForm.FormD))
        {
            if (c >= ' ' && c <= '~') b.Append(c);
            else if (char.IsWhiteSpace(c)) b.Append(' ');
        }
        return System.Text.RegularExpressions.Regex.Replace(b.ToString(), @"\s+", " ").Trim();
    }

    // внутреннее имя своей песни в игре: HS<номер>_<Название латиницей> (ассет звука, сегменты, фраза)
    static string TrackName(Song s, int num)
    {
        var sb = new StringBuilder();
        bool up = true;
        foreach (char ch in Game(s.title))
        {
            if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) { sb.Append(up ? char.ToUpperInvariant(ch) : ch); up = false; }
            else up = true;
            if (sb.Length >= 24) break;
        }
        return "HS" + num + (sb.Length > 0 ? "_" + sb : "");
    }

    static uint BE32(byte[] b, int o) { return (uint)(b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3]); }

    static byte[] ModIcon()
    {
        string p = Path.Combine(App.WebDir, "img", "modicon.png");
        if (File.Exists(p)) return File.ReadAllBytes(p);
        using (var bmp = new Bitmap(64, 64))
        using (var g = Graphics.FromImage(bmp))
        using (var ms = new MemoryStream())
        {
            g.Clear(Color.FromArgb(255, 61, 127));
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            return ms.ToArray();
        }
    }

    static object Get(object o, string p) { return o.GetType().GetProperty(p).GetValue(o); }
    static void Set(object o, string p, object v) { o.GetType().GetProperty(p).SetValue(o, v); }
    static string Str(object o, string prop) { var pi = o.GetType().GetProperty(prop); object v = pi == null ? null : pi.GetValue(o); return v == null ? "" : v.ToString(); }
    static void SetStr(object o, string prop, string val)
    {
        var pi = o.GetType().GetProperty(prop);
        pi.SetValue(o, pi.PropertyType == typeof(string) ? (object)val : Activator.CreateInstance(pi.PropertyType, new object[] { val }));
    }
}

class Lg : ILogger
{
    public void Log(string t, params object[] v) { }
    public void LogWarning(string t, params object[] v) { App.Log("frosty WARN " + t); }
    public void LogError(string t, params object[] v) { App.Log("frosty ERR " + t); }
}
