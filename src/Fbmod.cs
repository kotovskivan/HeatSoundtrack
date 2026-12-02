// .fbmod v6 (форк HarGabt 1.0.7, им программа пишет мод) -> v5 (официальный Frosty Mod Manager 1.0.6.x — под ним живет UNITE). 02.12.2026.
// Режим «Совместимо с UNITE» (Worker, unite): официальный 1.0.6.x читает только версию <= 5 (FrostyModReader: версия > 5 -> IsValid = false, мод пропущен).
// Разница v5 / v6 (сверено на модах и исходниках обоих, knowledge/dvizhki-i-instrumenty.md): номер версии; у записи чанка v6 в конце
// superBundlesToAdd (int count + count*int) — убираем; dataOffset сдвигается на вырезанное. Таблица данных и сами данные — байт в байт.
// Заодно проверка: в моде для 1.0.6.x не должно быть ни одного нового ассета (флаг 0x08) и бандлов на добавление — их Heat в 1.0.6.x не пишет.
// Тот же разбор — outputs/nfs-heat/pravka-fmm-import/skripty/fbmod_v6_v5.py (проверен читалками обоих Frosty).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

static class Fbmod
{
    const ulong MAGIC = 0x01005954534F5246;

    // raw (02.12 FULL3): EBX, чьи данные в моде заменить готовыми байтами (имя -> несжатый EBX). Нужно для music_control: правка 1 байта по оригиналу игры,
    // а писатель Frosty (EbxWriter) у некоторых типов переставляет поля (краш микшера 19.11). Запись (имя, бандлы, флаги) — от Frosty; меняем ее sha1 / size
    // и блок данных: сжатие тем же Utils.CompressFile, что у Frosty (EbxResource: CompressFile(..., compressionOverride: Default)), sha1 = SHA1 сжатого блока
    // (сверено на FULL2: у всех записей так), size = длина несжатого. Нет raw — данные копируются байт в байт, как раньше.
    public static void ToV5(string src, string dst, Dictionary<string, byte[]> raw = null)
    {
        using (var f = new FileStream(src, FileMode.Open, FileAccess.Read))
        {
            var head = new byte[Math.Min(f.Length, 16 * 1024 * 1024)];
            int got = 0; while (got < head.Length) { int k = f.Read(head, got, head.Length - got); if (k <= 0) break; got += k; }
            int pos = 0;
            Func<int> i32 = () => { int v = BitConverter.ToInt32(head, pos); pos += 4; return v; };
            Func<long> i64 = () => { long v = BitConverter.ToInt64(head, pos); pos += 8; return v; };
            Action cstr = () => { int e = Array.IndexOf(head, (byte)0, pos); if (e < 0) throw new Exception("fbmod: string"); pos = e + 1; };
            if (BitConverter.ToUInt64(head, 0) != MAGIC) throw new Exception("fbmod: not FBMOD");
            pos = 8;
            int ver = i32();
            if (ver != 6) throw new Exception("fbmod: version " + ver + ", expected 6");
            long doff = i64(); i32();                      // dataOffset, dataCount
            int pl = head[pos]; pos += 1 + pl;             // профиль
            i32();                                         // head (версия игры)
            for (int i = 0; i < 6; i++) cstr();            // title, author, category, version, description, link
            int cnt = i32();
            var cut = new List<int[]>();                   // [позиция, длина] хвостов чанков
            var repl = new Dictionary<int, byte[]>();      // индекс блока данных -> новый сжатый блок (raw)
            var useIdx = new Dictionary<int, int>();       // сколько записей ссылаются на блок
            for (int i = 0; i < cnt; i++)
            {
                int typ = head[pos]; pos += 1;
                int idx = i32(); int ns = pos; cstr();
                string nm = Encoding.UTF8.GetString(head, ns, pos - 1 - ns);
                if (idx != -1)
                {
                    int u; useIdx[idx] = useIdx.TryGetValue(idx, out u) ? u + 1 : 1;
                    byte[] rb;
                    if (typ == 1 && raw != null && raw.TryGetValue(nm.ToLowerInvariant(), out rb))
                    {
                        byte[] comp = FrostySdk.Utils.CompressFile(rb, null, FrostySdk.Managers.Entries.ResourceType.Invalid, FrostySdk.CompressionType.Default, 0);
                        byte[] back; using (var cr = new FrostySdk.IO.CasReader(new MemoryStream(comp), null)) back = cr.Read();
                        if (!back.SequenceEqual(rb)) throw new Exception("fbmod: raw ebx " + nm + " does not decompress back");
                        byte[] sha; using (var h = System.Security.Cryptography.SHA1.Create()) sha = h.ComputeHash(comp);
                        Array.Copy(sha, 0, head, pos, 20);
                        Array.Copy(BitConverter.GetBytes((long)rb.Length), 0, head, pos + 20, 8);
                        repl[idx] = comp;
                        App.Log("fbmod: raw ebx " + nm + " -> data " + idx + " (" + rb.Length + " B, packed " + comp.Length + " B, block type " + comp[4].ToString("X2") + ")");
                    }
                    pos += 20; i64();                      // sha1, size
                    int fl = head[pos]; pos += 1; i32(); cstr();   // flags, handler, userData
                    if ((fl & 0x08) != 0 && typ != 0) throw new Exception("fbmod: added asset in UNITE mod (type " + typ + ")");
                }
                int nb = i32();
                if (nb > 0 && typ != 0 && typ != 4) throw new Exception("fbmod: bundles to add in UNITE mod (type " + typ + ")");
                pos += 4 * nb;
                if (typ == 2) { pos += 4 + 8; int ml = i32(); pos += ml; }   // Res: resType, resRid, resMeta
                else if (typ == 3)
                {
                    pos += 24;                             // rangeStart, rangeEnd, logicalOffset, logicalSize, h32, firstMip
                    int at = pos; int c = i32(); pos += 4 * c;
                    if (c != 0) throw new Exception("fbmod: superbundles to add in UNITE mod");
                    cut.Add(new[] { at, pos - at });
                }
            }
            if (pos != doff) throw new Exception("fbmod: records end " + pos + " != dataOffset " + doff);
            if (raw != null && repl.Count != raw.Count) throw new Exception("fbmod: raw ebx " + repl.Count + " of " + raw.Count + " found in mod");
            foreach (int k in repl.Keys) if (useIdx[k] != 1) throw new Exception("fbmod: raw ebx data " + k + " shared by " + useIdx[k] + " records");
            var o = new MemoryStream();
            int last = 0, removed = 0;
            foreach (var c in cut) { o.Write(head, last, c[0] - last); last = c[0] + c[1]; removed += c[1]; }
            o.Write(head, last, (int)doff - last);
            byte[] hb = o.ToArray();
            Array.Copy(BitConverter.GetBytes(5), 0, hb, 8, 4);
            Array.Copy(BitConverter.GetBytes(doff - removed), 0, hb, 12, 8);
            using (var g = new FileStream(dst, FileMode.Create, FileAccess.Write))
            {
                g.Write(hb, 0, hb.Length);
                f.Position = doff;
                if (repl.Count == 0) f.CopyTo(g, 4 * 1024 * 1024);
                else
                {
                    // таблица (смещение, размер) x dataCount и блоки подряд (FrostyModWriter.Manifest.Write); замененные блоки — новые, остальные — копией
                    int dc = BitConverter.ToInt32(head, 20);
                    var tab = new byte[16 * dc]; int tg = 0; while (tg < tab.Length) { int k = f.Read(tab, tg, tab.Length - tg); if (k <= 0) throw new Exception("fbmod: data table"); tg += k; }
                    long baseOff = doff + 16L * dc, cur = 0;
                    var nt = new byte[16 * dc];
                    for (int i = 0; i < dc; i++)
                    {
                        long sz = repl.ContainsKey(i) ? repl[i].Length : BitConverter.ToInt64(tab, 16 * i + 8);
                        Array.Copy(BitConverter.GetBytes(cur), 0, nt, 16 * i, 8); Array.Copy(BitConverter.GetBytes(sz), 0, nt, 16 * i + 8, 8);
                        cur += sz;
                    }
                    g.Write(nt, 0, nt.Length);
                    var buf = new byte[4 * 1024 * 1024];
                    for (int i = 0; i < dc; i++)
                    {
                        if (repl.ContainsKey(i)) { g.Write(repl[i], 0, repl[i].Length); continue; }
                        long bo = BitConverter.ToInt64(tab, 16 * i), left = BitConverter.ToInt64(tab, 16 * i + 8);
                        f.Position = baseOff + bo;
                        while (left > 0) { int k = f.Read(buf, 0, (int)Math.Min(buf.Length, left)); if (k <= 0) throw new Exception("fbmod: data " + i); g.Write(buf, 0, k); left -= k; }
                    }
                }
            }
            App.Log("fbmod v6 -> v5: " + cut.Count + " chunk tails cut (" + removed + " B), records " + cnt + (repl.Count > 0 ? ", raw ebx " + repl.Count : ""));
        }
    }

    // готовый мод: данные EBX из raw читаются читалкой Frosty (FrostyModReader + CasReader) байт в байт; запись — Modify (не новый ассет)
    public static void CheckRaw(string path, Dictionary<string, byte[]> raw)
    {
        int ok = 0;
        using (var st = File.OpenRead(path)) using (var r = new Frosty.Core.IO.FrostyModReader(st))
        {
            if (!r.IsValid) throw new Exception("fbmod: check - mod not valid");
            r.ReadModDetails();
            foreach (var x in r.ReadResources().Where(x => x.Type == Frosty.Core.Mod.ModResourceType.Ebx).ToList())
            {
                byte[] want; if (!raw.TryGetValue(x.Name.ToLowerInvariant(), out want)) continue;
                byte[] got; using (var cr = new FrostySdk.IO.CasReader(new MemoryStream(r.GetResourceData(x)), null)) got = cr.Read();
                if (!got.SequenceEqual(want) || x.Size != want.Length || x.IsAdded) throw new Exception("fbmod: check - " + x.Name + " differs in mod");
                ok++;
            }
        }
        if (ok != raw.Count) throw new Exception("fbmod: check - raw ebx " + ok + " of " + raw.Count);
        App.Log("fbmod: check - raw ebx " + ok + " read back byte for byte");
    }
}
