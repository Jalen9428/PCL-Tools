// PCL Tools —— WPF 版（PCL 风格界面：无边框圆角窗口、渐变标题栏、页面切换动画）
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace PclTools
{
    internal class KeyData
    {
        public byte[] D;
        public byte[] X;
        public byte[] Y;
        public string PubB64;
    }

    internal class CodeResult
    {
        public bool Ok;
        public bool Official;
        public bool Mine;
        public string Features = "";
        public string Payload = "";
        public string Error = "";
    }

    // ======================================================================
    //  Core：土豆码 / 设置加密 / 识别码 / 主题设置
    // ======================================================================
    internal static class Core
    {
        public const string OfficialPub =
            "RUNTMSAAAAC4QTUNAewh23Q4Q6koHkyIrDIIZUSbua23sf2DiZmIRwSzadISDRyTVTbuWniH3KR7rKj8XBsabms1be6i3c+S";

        public static string BaseDir = AppDomain.CurrentDomain.BaseDirectory;

        // ---------------- 基础工具 ----------------
        public static ulong StableHash(string s)
        {
            ulong n = 5381UL;
            for (int i = 0; i < s.Length; i++) n = (n << 5) ^ n ^ (ulong)s[i];
            return n ^ 0xA98F501BC684032FUL;
        }

        public static string EnsureLength(string s, char pad, int len)
        {
            if (s == null) s = "";
            if (s.Length <= len) return s.PadLeft(len, pad);
            return s.Substring(0, len);
        }

        public static string Hex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 2);
            for (int i = 0; i < b.Length; i++) sb.Append(b[i].ToString("X2"));
            return sb.ToString();
        }

        public static byte[] FromHex(string s)
        {
            var b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return b;
        }

        // ---------------- 识别码 ----------------
        public static string DetectIdentify(out string detail)
        {
            detail = "";
            try
            {
                string lc = null, seed = null;
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\HardwareConfig"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("LastConfig");
                        if (v != null) lc = v.ToString();
                    }
                }
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\PCL"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("Identify");
                        if (v != null) seed = v.ToString();
                    }
                }
                if (string.IsNullOrEmpty(lc) || string.IsNullOrEmpty(seed))
                {
                    detail = "缺少硬件指纹或本地种子，请先运行一次 PCL";
                    return "";
                }
                string raw = lc.Trim('{', '}').ToUpperInvariant() + seed;
                string text3 = EnsureLength(StableHash(raw).ToString("X"), '7', 16);
                string ident = text3.Substring(4, 4) + "-" + text3.Substring(12, 4) + "-" +
                               text3.Substring(0, 4) + "-" + text3.Substring(8, 4);
                detail = "LastConfig=" + lc + "  种子=" + seed + "  中间值=" + text3;
                return ident;
            }
            catch (Exception ex)
            {
                detail = ex.Message;
                return "";
            }
        }

        // ---------------- 密钥 ----------------
        public static string KeyFile
        {
            get { return Path.Combine(Path.Combine(BaseDir, "data"), "potato_key.txt"); }
        }

        public static KeyData LoadOrCreateKey()
        {
            if (File.Exists(KeyFile))
            {
                var k = new KeyData();
                foreach (string line in File.ReadAllLines(KeyFile, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i < 0) continue;
                    string name = line.Substring(0, i).Trim();
                    string val = line.Substring(i + 1).Trim();
                    if (name == "d") k.D = FromHex(val);
                    else if (name == "x") k.X = FromHex(val);
                    else if (name == "y") k.Y = FromHex(val);
                    else if (name == "pub") k.PubB64 = val;
                }
                if (k.D != null && k.X != null && k.Y != null && !string.IsNullOrEmpty(k.PubB64)) return k;
            }
            return CreateKey();
        }

        public static KeyData CreateKey()
        {
            var k = new KeyData();
            using (ECDsa ec = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                ECParameters p = ec.ExportParameters(true);
                k.D = p.D;
                k.X = p.Q.X;
                k.Y = p.Q.Y;
                byte[] blob = new byte[72];
                blob[0] = 0x45; blob[1] = 0x43; blob[2] = 0x53; blob[3] = 0x31;
                blob[4] = 0x20;
                Buffer.BlockCopy(k.X, 0, blob, 8, 32);
                Buffer.BlockCopy(k.Y, 0, blob, 40, 32);
                k.PubB64 = Convert.ToBase64String(blob);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(KeyFile));
            var sb = new StringBuilder();
            sb.AppendLine("# PCL Tools · 本机签名密钥（请勿泄露）");
            sb.AppendLine("d=" + Hex(k.D));
            sb.AppendLine("x=" + Hex(k.X));
            sb.AppendLine("y=" + Hex(k.Y));
            sb.AppendLine("pub=" + k.PubB64);
            File.WriteAllText(KeyFile, sb.ToString(), new UTF8Encoding(false));
            return k;
        }

        // ---------------- 签名 / 验签 ----------------
        public static byte[] Sign(string message, KeyData k)
        {
            using (ECDsa ec = ECDsa.Create())
            {
                var p = new ECParameters();
                p.Curve = ECCurve.NamedCurves.nistP256;
                p.D = k.D;
                p.Q = new ECPoint();
                p.Q.X = k.X;
                p.Q.Y = k.Y;
                ec.ImportParameters(p);
                return ec.SignData(Encoding.UTF8.GetBytes(message), HashAlgorithmName.SHA256);
            }
        }

        public static bool Verify(string message, byte[] sig, string pubB64)
        {
            try
            {
                byte[] raw = Convert.FromBase64String(pubB64);
                if (raw.Length != 72 || raw[0] != 0x45) return false;
                byte[] qx = new byte[32];
                byte[] qy = new byte[32];
                Buffer.BlockCopy(raw, 8, qx, 0, 32);
                Buffer.BlockCopy(raw, 40, qy, 0, 32);
                if (sig == null || sig.Length != 64) return false;
                using (ECDsa ec = ECDsa.Create())
                {
                    var p = new ECParameters();
                    p.Curve = ECCurve.NamedCurves.nistP256;
                    p.Q = new ECPoint();
                    p.Q.X = qx;
                    p.Q.Y = qy;
                    ec.ImportParameters(p);
                    return ec.VerifyData(Encoding.UTF8.GetBytes(message), sig, HashAlgorithmName.SHA256);
                }
            }
            catch
            {
                return false;
            }
        }

        // ---------------- 土豆码格式 ----------------
        public static string Esc(string b64)
        {
            return b64.Replace("p", "%").Replace("=", "p");
        }

        public static string Unesc(string s)
        {
            return s.Replace("p", "=").Replace("%", "p");
        }

        public static string BuildCode(string identify, string features, KeyData k)
        {
            string msg = identify + "11" + features;
            byte[] sig = Sign(msg, k);
            string a = Esc(Convert.ToBase64String(sig));
            string b = Esc(Convert.ToBase64String(Encoding.UTF8.GetBytes(features)));
            return "CD11" + a + "#" + b;
        }

        public static CodeResult ParseCode(string code, string identify, KeyData mine)
        {
            var r = new CodeResult();
            code = (code ?? "").Trim();
            if (code.Length == 0) { r.Error = "土豆码为空"; return r; }
            if (!code.StartsWith("CD", StringComparison.OrdinalIgnoreCase) || code.IndexOf('#') < 0)
            { r.Error = "不是土豆码（应以 CD 开头且包含 #）"; return r; }
            if (code.Length < 8) { r.Error = "土豆码过短"; return r; }
            if (code[2] > '1') { r.Error = "该土豆码需要更新版本的 PCL"; return r; }
            if (code[3] < '1') { r.Error = "该土豆码已过期"; return r; }
            if (!code.StartsWith("CD", StringComparison.Ordinal)) { r.Error = "土豆码区分大小写"; return r; }
            string[] parts;
            try
            {
                parts = Unesc(code.Substring(4)).Split('#');
            }
            catch (Exception ex) { r.Error = "解码失败：" + ex.Message; return r; }
            if (parts.Length < 2) { r.Error = "土豆码结构不正确"; return r; }
            byte[] sig, payload;
            try
            {
                sig = Convert.FromBase64String(parts[0]);
                payload = Convert.FromBase64String(parts[1]);
            }
            catch (Exception ex) { r.Error = "Base64 解码失败：" + ex.Message; return r; }
            string text = Encoding.UTF8.GetString(payload);
            string msg = identify + code[2].ToString() + code[3].ToString() + text;
            r.Payload = text;
            r.Official = Verify(msg, sig, OfficialPub);
            if (mine != null) r.Mine = Verify(msg, sig, mine.PubB64);
            if (!r.Official && !r.Mine)
            {
                r.Error = "签名校验失败（该码不是为当前识别码签发的，或签名被改过）";
                return r;
            }
            var list = text.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).Distinct().ToList();
            r.Features = string.Join(", ", list.ToArray());
            r.Ok = true;
            return r;
        }

        // ---------------- PCL 设置（DES + 注册表） ----------------
        public static string DesKey(string identify)
        {
            string s = StableHash("PCL" + identify).ToString();
            return EnsureLength(s, 'X', 8).Substring(0, 8);
        }

        public static string DesEncrypt(string text, string identify)
        {
            byte[] key = Encoding.UTF8.GetBytes(DesKey(identify));
            using (var des = new DESCryptoServiceProvider())
            {
                des.Key = key;
                des.IV = Encoding.UTF8.GetBytes("95168702");
                des.Mode = CipherMode.CBC;
                des.Padding = PaddingMode.PKCS7;
                using (var ms = new MemoryStream())
                {
                    using (var cs = new CryptoStream(ms, des.CreateEncryptor(), CryptoStreamMode.Write))
                    {
                        byte[] b = Encoding.UTF8.GetBytes(text);
                        cs.Write(b, 0, b.Length);
                    }
                    return Convert.ToBase64String(ms.ToArray());
                }
            }
        }

        public static string DesDecrypt(string b64, string identify)
        {
            byte[] key = Encoding.UTF8.GetBytes(DesKey(identify));
            using (var des = new DESCryptoServiceProvider())
            {
                des.Key = key;
                des.IV = Encoding.UTF8.GetBytes("95168702");
                des.Mode = CipherMode.CBC;
                des.Padding = PaddingMode.PKCS7;
                byte[] data = Convert.FromBase64String(b64);
                using (var ms = new MemoryStream())
                {
                    using (var cs = new CryptoStream(ms, des.CreateDecryptor(), CryptoStreamMode.Write))
                    {
                        cs.Write(data, 0, data.Length);
                    }
                    return Encoding.UTF8.GetString(ms.ToArray());
                }
            }
        }

        public static object ReadRaw(string name)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\PCL"))
            {
                if (k == null) return null;
                return k.GetValue(name);
            }
        }

        public static void WriteRaw(string name, string value)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\PCL"))
            {
                k.SetValue(name, value, RegistryValueKind.String);
            }
        }

        public static string ReadEncrypted(string name, string identify, string fallback)
        {
            object v = ReadRaw(name);
            if (v == null) return fallback;
            try { return DesDecrypt(v.ToString(), identify); }
            catch { return fallback; }
        }

        public static void WriteEncrypted(string name, string plain, string identify)
        {
            WriteRaw(name, DesEncrypt(plain, identify));
        }

        public static List<string> SplitList(string s)
        {
            return (s ?? "").Split('|').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        }

        public static string UnlockTheme(int id, string identify, out bool changed)
        {
            string cur = ReadEncrypted("UiLauncherThemeHide2", identify, "0|1|2|3|4");
            List<string> list = SplitList(cur);
            changed = !list.Contains(id.ToString());
            if (changed)
            {
                list.Add(id.ToString());
                WriteEncrypted("UiLauncherThemeHide2", string.Join("|", list.ToArray()), identify);
            }
            return string.Join("|", list.ToArray());
        }

        /// <summary>直接设置解锁列表（用于清理无效项），返回新的完整列表（竖线分隔）。</summary>
        public static string SetUnlockedThemes(string identify, IEnumerable<int> ids)
        {
            var list = new List<int>();
            foreach (int i in ids) if (!list.Contains(i)) list.Add(i);
            list.Sort();
            var parts = new List<string>();
            foreach (int i in list) parts.Add(i.ToString());
            string text = string.Join("|", parts.ToArray());
            WriteEncrypted("UiLauncherThemeHide2", text, identify);
            return text;
        }

        public static List<string> GetUnlockedThemes(string identify)
        {
            return SplitList(ReadEncrypted("UiLauncherThemeHide2", identify, "0|1|2|3|4"));
        }

        /// <summary>可锁定/解锁的普通隐藏主题：5、6、7、9–13。8/14 判定方式不同，42 恒解锁，0–4 是默认主题。</summary>
        public static bool IsLockableTheme(int id)
        {
            return id == 5 || id == 6 || id == 7 || id == 9 || id == 10 || id == 11 || id == 12 || id == 13;
        }

        /// <summary>锁定主题：从 UiLauncherThemeHide2 里移除该 id（PCL 视 hide2 为"已解锁"集合）。</summary>
        public static string LockTheme(int id, string identify, out bool changed)
        {
            string cur = ReadEncrypted("UiLauncherThemeHide2", identify, "0|1|2|3|4");
            List<string> list = SplitList(cur);
            changed = list.Remove(id.ToString());
            if (changed) WriteEncrypted("UiLauncherThemeHide2", string.Join("|", list.ToArray()), identify);
            return string.Join("|", list.ToArray());
        }

        /// <summary>一键锁定全部普通隐藏主题，返回被移除的 id。</summary>
        public static List<int> LockAllHiddenThemes(string identify)
        {
            string cur = ReadEncrypted("UiLauncherThemeHide2", identify, "0|1|2|3|4");
            var keep = new List<string>();
            var removed = new List<int>();
            foreach (string s in SplitList(cur))
            {
                int v;
                if (int.TryParse(s, out v) && IsLockableTheme(v))
                {
                    if (!removed.Contains(v)) removed.Add(v);
                    continue;
                }
                keep.Add(s);
            }
            WriteEncrypted("UiLauncherThemeHide2", string.Join("|", keep.ToArray()), identify);
            removed.Sort();
            return removed;
        }

        // ---------------- PCL 路径 ----------------
        public static string FindPclExe()
        {
            var cands = new List<string>();
            string env = Environment.GetEnvironmentVariable("PCL_PATH");
            if (!string.IsNullOrEmpty(env))
            {
                if (Directory.Exists(env)) cands.Add(Path.Combine(env, "Plain Craft Launcher 2.exe"));
                else cands.Add(env);
            }
            cands.Add(Path.Combine(BaseDir, @"..\PCL2\Plain Craft Launcher 2.exe"));
            cands.Add(Path.Combine(BaseDir, @"..\PCL\Plain Craft Launcher 2.exe"));
            cands.Add(Path.Combine(BaseDir, @"PCL2\Plain Craft Launcher 2.exe"));
            cands.Add(Path.Combine(BaseDir, "Plain Craft Launcher 2.exe"));
            cands.Add(@"D:\Program Files\PCL2\Plain Craft Launcher 2.exe");
            cands.Add(@"D:\PCL2\Plain Craft Launcher 2.exe");
            cands.Add(@"D:\Program Files\PCL\Plain Craft Launcher 2.exe");
            cands.Add(@"C:\Program Files\PCL2\Plain Craft Launcher 2.exe");
            cands.Add(@"E:\PCL2\Plain Craft Launcher 2.exe");
            cands.Add(@"D:\PCL\Plain Craft Launcher 2.exe");
            foreach (string c in cands)
            {
                try
                {
                    string full = Path.GetFullPath(c);
                    if (File.Exists(full)) return full;
                }
                catch { }
            }
            // 桌面快捷方式
            try
            {
                string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Plain Craft Launcher 2.lnk");
                if (File.Exists(lnk))
                {
                    string target = ShortcutTarget(lnk);
                    if (target != null && File.Exists(target)) return target;
                }
            }
            catch { }
            return null;
        }

        private static string ShortcutTarget(string lnk)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return null;
                object shell = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                return (string)sc.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null);
            }
            catch { return null; }
        }

        public static bool PclRunning()
        {
            try
            {
                int me = System.Diagnostics.Process.GetCurrentProcess().Id;
                foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcesses())
                {
                    try
                    {
                        if (p.Id == me) continue;
                        if (p.ProcessName.StartsWith("Plain Craft Launcher", StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        public static string SetupIniPath(string exePath)
        {
            return Path.Combine(Path.GetDirectoryName(exePath), @"PCL\Setup.ini");
        }

        /// <summary>以共享方式读文本行，避免 PCL 正占用 Setup.ini 时抛 IOException。</summary>
        internal static string[] ReadAllLinesShared(string path, int retries)
        {
            for (int i = 0; i < retries; i++)
            {
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        var list = new List<string>();
                        string line;
                        while ((line = sr.ReadLine()) != null) list.Add(line);
                        return list.ToArray();
                    }
                }
                catch (IOException) { System.Threading.Thread.Sleep(40); }
                catch (UnauthorizedAccessException) { System.Threading.Thread.Sleep(40); }
            }
            return null;
        }
        /// <summary>重试式整文件写入，避免 PCL 占用 Setup.ini 时失败。</summary>
        internal static bool WriteAllLinesShared(string path, string[] lines)
        {
            string tmp = path + ".pcltools.tmp";
            try { File.WriteAllLines(tmp, lines, new UTF8Encoding(false)); }
            catch (IOException) { return false; }
            for (int i = 0; i < 10; i++)
            {
                try
                {
                    File.Copy(tmp, path, true);
                    File.Delete(tmp);
                    return true;
                }
                catch (IOException) { System.Threading.Thread.Sleep(50); }
                catch (UnauthorizedAccessException) { System.Threading.Thread.Sleep(50); }
            }
            try { File.Delete(tmp); } catch { }
            return false;
        }
        public static string ReadThemeInIni(string exePath)
        {
            string ini = SetupIniPath(exePath);
            if (!File.Exists(ini)) return null;
            string[] sharedLines = ReadAllLinesShared(ini, 6); if (sharedLines == null) return null; foreach (string line in sharedLines)
            {
                string t = line.Trim();
                if (t.StartsWith("UiLauncherTheme:", StringComparison.OrdinalIgnoreCase))
                    return t.Substring("UiLauncherTheme:".Length).Trim();
            }
            return null;
        }

        public static void SetThemeInIni(string exePath, int id)
        {
            string ini = SetupIniPath(exePath);
            if (!File.Exists(ini)) return;
            string[] lines = ReadAllLinesShared(ini, 6);
            if (lines == null) return;
            bool done = false;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("UiLauncherTheme:", StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = "UiLauncherTheme:" + id.ToString();
                    done = true;
                    break;
                }
            }
            var list = new List<string>(lines);
            if (!done) list.Add("UiLauncherTheme:" + id.ToString());
            WriteAllLinesShared(ini, list.ToArray());
        }

        // ---------------- 主题与外观设置（Setup.ini） ----------------
        public static string ReadIniValue(string exePath, string key)
        {
            string ini = SetupIniPath(exePath);
            if (!File.Exists(ini)) return null;
            string[] sharedLines = ReadAllLinesShared(ini, 6); if (sharedLines == null) return null; foreach (string line in sharedLines)
            {
                string t = line.Trim();
                if (t.StartsWith(key + ":", StringComparison.OrdinalIgnoreCase))
                    return t.Substring(key.Length + 1).Trim();
            }
            return null;
        }

        public static void WriteIniValue(string exePath, string key, string value)
        {
            string ini = SetupIniPath(exePath);
            if (!File.Exists(ini)) return;
            string[] sharedNow = ReadAllLinesShared(ini, 6);
            if (sharedNow == null) return;
            var lines = new List<string>(sharedNow);
            bool done = false;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].TrimStart().StartsWith(key + ":", StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = key + ":" + value;
                    done = true;
                    break;
                }
            }
            if (!done) lines.Add(key + ":" + value);
            WriteAllLinesShared(ini, lines.ToArray());
        }

        /// <summary>读取主题设置：{theme, hue, sat, light, delta}；theme 为 -1 表示没读到。</summary>
        public static int[] ReadThemeSettings(string exePath)
        {
            var v = new int[] { -1, 180, 80, 20, 90 };
            int x;
            string s = ReadThemeInIni(exePath);
            if (s != null && int.TryParse(s, out x)) v[0] = x;
            if (int.TryParse(ReadIniValue(exePath, "UiLauncherHue") ?? "", out x)) v[1] = x;
            if (int.TryParse(ReadIniValue(exePath, "UiLauncherSat") ?? "", out x)) v[2] = x;
            if (int.TryParse(ReadIniValue(exePath, "UiLauncherLight") ?? "", out x)) v[3] = x;
            if (int.TryParse(ReadIniValue(exePath, "UiLauncherDelta") ?? "", out x)) v[4] = x;
            return v;
        }

        public static string PicturesDir(string exePath)
        {
            return Path.Combine(Path.GetDirectoryName(exePath), @"PCL\Pictures");
        }

        public static string[] ListBackgrounds(string exePath)
        {
            string dir = PicturesDir(exePath);
            if (!Directory.Exists(dir)) return new string[0];
            var list = new List<string>();
            foreach (string f in Directory.GetFiles(dir))
            {
                string e = Path.GetExtension(f).ToLowerInvariant();
                if (e == ".ini" || e == ".db") continue;
                list.Add(f);
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list.ToArray();
        }

        /// <summary>把图片复制进 PCL\Pictures（PCL 会从中随机取一张当背景）。返回目标路径。</summary>
        public static string AddBackground(string exePath, string sourceFile)
        {
            string dir = PicturesDir(exePath);
            Directory.CreateDirectory(dir);
            string name = Path.GetFileName(sourceFile);
            string dest = Path.Combine(dir, name);
            if (File.Exists(dest))
            {
                string stem = Path.GetFileNameWithoutExtension(name);
                string ext = Path.GetExtension(name);
                int i = 2;
                while (File.Exists(dest)) { dest = Path.Combine(dir, stem + " (" + i + ")" + ext); i++; }
            }
            File.Copy(sourceFile, dest, false);
            return dest;
        }

        // ---------------- 公钥替换 ----------------
        public static string BackupDir
        {
            get { return Path.Combine(BaseDir, "backup"); }
        }

        /// <summary>原版备份。文件名带上版本号，PCL 升级后会自动备份新版本，不会拿旧版覆盖回去。</summary>
        public static string BackupPath(string exePath)
        {
            Directory.CreateDirectory(BackupDir);
            string ver = null;
            try { ver = System.Diagnostics.FileVersionInfo.GetVersionInfo(exePath).FileVersion; } catch { }
            string name = Path.GetFileName(exePath);
            string legacy = Path.Combine(BackupDir, name + ".bak");
            string path = legacy;
            if (!string.IsNullOrEmpty(ver)) path = Path.Combine(BackupDir, name + "." + ver + ".bak");

            // 早期版本只存一个不带版本号的 .bak：若它正好对应当前版本，就复制一份成新命名，省得用户重装。
            if (path != legacy && !File.Exists(path) && File.Exists(legacy))
            {
                string legacyVer = null;
                try { legacyVer = System.Diagnostics.FileVersionInfo.GetVersionInfo(legacy).FileVersion; } catch { }
                if (legacyVer == ver)
                {
                    try { File.Copy(legacy, path); } catch { }
                }
            }
            return path;
        }

        public static bool PublicKeyInstalled(string exePath, string pubB64)
        {
            // 新方案：exe 里多了一个 PCL.DualVerify 类型
            if (HasDualVerify(exePath)) return true;
            // 旧方案：把内置公钥字符串等长替换成本机公钥
            byte[] data = File.ReadAllBytes(exePath);
            byte[] mine = Encoding.Unicode.GetBytes(pubB64);
            return IndexOf(data, mine) >= 0;
        }

        /// <summary>exe 里是否已有 PCL.DualVerify（双公钥方案）。用元数据字符串判断，比开 Cecil 稳。</summary>
        public static bool HasDualVerify(string exePath)
        {
            if (!File.Exists(exePath)) return false;
            try
            {
                byte[] data = File.ReadAllBytes(exePath);
                return IndexOf(data, Encoding.UTF8.GetBytes("DualVerify")) >= 0;
            }
            catch { return false; }
        }

        public static int IndexOf(byte[] hay, byte[] needle)
        {
            for (int i = 0; i <= hay.Length - needle.Length; i++)
            {
                int j = 0;
                while (j < needle.Length && hay[i + j] == needle[j]) j++;
                if (j == needle.Length) return i;
            }
            return -1;
        }

        public static string InstallPublicKey(string exePath, string newPubB64)
        {
            if (newPubB64.Length != OfficialPub.Length)
                throw new Exception("公钥长度不匹配");
            if (PublicKeyInstalled(exePath, newPubB64)) return "已经安装过双公钥，无需重复操作";
            return Patcher.ApplyDualVerify(exePath, OfficialPub, newPubB64);
        }

        public static string RestoreOfficialKey(string exePath)
        {
            string bak = BackupPath(exePath);
            if (!File.Exists(bak)) return "没有找到备份文件，无法还原";
            File.Copy(bak, exePath, true);
            return "已从备份还原 PCL 主程序";
        }
    }

    // ======================================================================
    //  ThemeKit：PCL 主题列表（含星空蓝 42）
    // ======================================================================
    internal class ThemeItem
    {
        public int Id;
        public string Name;
        public string Desc;
        public bool Hidden;

        public ThemeItem(int id, string name, string desc, bool hidden)
        {
            Id = id; Name = name; Desc = desc; Hidden = hidden;
        }

        public override string ToString()
        {
            return Name + "（Id " + Id + "）";
        }
    }

    internal static class ThemeKit
    {
        public static readonly List<ThemeItem> All = new List<ThemeItem>
        {
            new ThemeItem(0,  "龙猫蓝",   "PCL 默认主题", false),
            new ThemeItem(1,  "甜柠青",   "默认可选", false),
            new ThemeItem(2,  "小草绿",   "默认可选", false),
            new ThemeItem(3,  "菠萝黄",   "默认可选", false),
            new ThemeItem(4,  "橡木棕",   "默认可选", false),
            new ThemeItem(5,  "玄素黑",   "隐藏主题：在主题列表里多次点击未解锁的玄素黑即可解锁", true),
            new ThemeItem(6,  "铁杆粉",   "隐藏主题：启动 99 次解锁", true),
            new ThemeItem(7,  "神秘紫",   "隐藏主题：点击 Dev0.4.4 版本中的隐藏按钮解锁", true),
            new ThemeItem(8,  "秋仪金",   "特殊主题：需 Rank ≥ 23（如 Rank23 土豆码）才会解锁，判定不走 UiLauncherThemeHide2", true),
            new ThemeItem(9,  "活跃橙",   "隐藏主题：反馈 Bug / PR 后由作者发放土豆码", true),
            new ThemeItem(10, "跳票红",   "隐藏主题：正版登录后解锁", true),
            new ThemeItem(11, "极客蓝",   "隐藏主题：进行解密游戏解锁（解锁答案可在“揭示极客蓝答案”中查看）", true),
            new ThemeItem(12, "滑稽彩",   "隐藏主题：愚人节成功点击一次「启动游戏」按钮解锁", true),
            new ThemeItem(13, "欧皇彩",   "隐藏主题：今日人品达到一次 100 解锁", true),
            new ThemeItem(14, "自定义",   "特殊主题：解锁 5–13 中的 5 个后自动可用，判定不走 UiLauncherThemeHide2", true),
            new ThemeItem(42, "星空蓝",   "PCL 内置但不在设置界面的可选列表中，本工具可一键启用", false),
        };

        public static ThemeItem Find(int id)
        {
            foreach (ThemeItem t in All) if (t.Id == id) return t;
            return null;
        }

        /// <summary>极客蓝解密游戏的土豆码：PuzzleUnlock-识别码后四位。</summary>
        public static string PuzzleUnlockCode(string identify)
        {
            if (string.IsNullOrEmpty(identify) || identify.Length < 4) return null;
            return "PuzzleUnlock-" + identify.Substring(identify.Length - 4);
        }

        /// <summary>把主题写入 PCL 的 Setup.ini，并在需要时解锁该主题。</summary>
        public static string Apply(string pclExe, string identify, int id, bool unlockHidden)
        {
            if (pclExe == null) throw new Exception("未找到 PCL 主程序");
            ThemeItem item = Find(id);
            if (item == null) throw new Exception("未知主题 Id：" + id);
            var sb = new StringBuilder();
            if (unlockHidden && (id == 8 || id == 14))
            {
                sb.AppendLine("主题 " + id + "（" + item.Name + "）的解锁判定与普通隐藏主题不同（"
                              + (id == 8 ? "看 Rank 等级" : "看已解锁的隐藏主题数量")
                              + "），已跳过写入 UiLauncherThemeHide2。");
            }
            else if (unlockHidden && identify != null && identify.Length > 0)
            {
                bool changed;
                string list = Core.UnlockTheme(id, identify, out changed);
                sb.AppendLine(changed ? "已把主题 " + id + "（" + item.Name + "）写入解锁列表。"
                                      : "主题 " + id + " 已在解锁列表中。");
                sb.AppendLine("UiLauncherThemeHide2 = " + list);
            }
            string ini = Core.SetupIniPath(pclExe);
            if (!File.Exists(ini))
                throw new Exception("未找到 PCL 的 Setup.ini：" + ini + "（请先运行一次 PCL）");
            Core.SetThemeInIni(pclExe, id);
            sb.AppendLine("已把 Setup.ini 的 UiLauncherTheme 设为 " + id + "（" + item.Name + "）。");
            sb.AppendLine("重新启动 PCL 后生效。");
            return sb.ToString();
        }
    }

    // ======================================================================
    //  Patcher：PCL 2.99 下载功能解锁（Mono.Cecil IL 补丁）
    // ======================================================================
    internal class PatchInfo
    {
        public string Name;
        public string Detail;
        public bool Applied;

        public PatchInfo() { }

        public PatchInfo(string name, string detail, bool applied)
        {
            Name = name;
            Detail = detail;
            Applied = applied;
        }
    }

    internal static class Patcher
    {
        public const string SupportedVersions = "2.99.0.0 / 2.99.0.1 / 2.99.1.0 / 2.99.1.1 / 2.99.2.0";

        static Patcher()
        {
            AppDomain.CurrentDomain.AssemblyResolve += ResolveCecil;
        }

        private static Assembly ResolveCecil(object sender, ResolveEventArgs e)
        {
            try
            {
                var name = new AssemblyName(e.Name).Name;
                if (name == "Mono.Cecil")
                {
                    using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("PclTools.Mono.Cecil.dll"))
                    {
                        if (s == null) return null;
                        using (var ms = new MemoryStream())
                        {
                            byte[] buf = new byte[8192];
                            int n;
                            while ((n = s.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                            return Assembly.Load(ms.ToArray());
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        /// <summary>官方原版 exe 的 SHA-256。用来判断"当前文件到底有没有被改过"，比逐个找 IL 特征靠谱。</summary>
        private static readonly Dictionary<string, string> OfficialHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "2.99.0.1", "2749AA5DE361FF35A857DD0CA6BA4B0C8AECAA68FEDEAC413F54CE3899DBA453" },
            { "2.99.1.0", "8B88692D38A6908D23FF255E3DD8CD18B43BD9A2A7AE4E58323A3CA756650B29" },
        { "2.99.1.1", "5F9015B4CC59BCEFBBFF4CA4AEE4ABBBCA0AFBD40960FF1A8E37B1A985DF0CE2" },
        { "2.99.2.0", "E06BBAF5A26D06105BFDAFACAC8CB9308BDF5725DB5010E332D984CF5411ADD6" },
        };

        public static string Sha256Hex(string path)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var fs = File.OpenRead(path))
            {
                byte[] h = sha.ComputeHash(fs);
                var sb = new StringBuilder(h.Length * 2);
                foreach (byte b in h) sb.Append(b.ToString("X2"));
                return sb.ToString();
            }
        }

        /// <summary>是否有该版本的原版哈希；没有就退回旧的逐项结构判断。</summary>
        public static bool HasOfficialHash(string version)
        {
            return !string.IsNullOrEmpty(version) && OfficialHashes.ContainsKey(version);
        }

        /// <summary>当前 exe 是否与该版本的官方原版完全一致。</summary>
        public static bool IsOfficialBuild(string exe)
        {
            string ver = VersionOf(exe);
            string off;
            if (!OfficialHashes.TryGetValue(ver ?? "", out off)) return false;
            try { return string.Equals(Sha256Hex(exe), off, StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        public static string VersionOf(string exe)
        {
            try { return System.Diagnostics.FileVersionInfo.GetVersionInfo(exe).FileVersion; }
            catch { return null; }
        }

        public static bool VersionSupported(string version)
        {
            if (string.IsNullOrEmpty(version)) return false;
            return version == "2.99.0.0" || version == "2.99.0.1" || version == "2.99.1.0" || version == "2.99.1.1" || version == "2.99.2.0";
        }

        // ---------------- 补丁状态 ----------------
        public static List<PatchInfo> GetStatus(string exe)
        {
            var list = new List<PatchInfo>();
            if (exe == null || !File.Exists(exe))
            {
                AddAll(list, false, "未找到 PCL 主程序");
                return list;
            }
            // 已知版本按「原版哈希 / 已改过」二态判断，避免逐项 IL 特征随版本漂移而误报
            string ver = null;
            try { ver = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe).FileVersion; } catch { }
            if (HasOfficialHash(ver))
            {
                bool official = IsOfficialBuild(exe);
                AddAll(list, !official, official ? "原版 PCL，未解锁" : "已解锁");
                // 「恢复自动更新」只撤销 P7：哈希已变但自更新其实是开着的，单独校正这一项
                if (!official)
                {
                    bool p7 = true;
                    try
                    {
                        var asm0 = Mono.Cecil.AssemblyDefinition.ReadAssembly(exe);
                        try
                        {
                            foreach (var item in list)
                            {
                                if (item.Name == "整合包安装调度")
                                    item.Applied = PackDispatchReady(asm0.MainModule);
                                else if (item.Name == "资源详情页一键安装")
                                    item.Applied = PackListReady(asm0.MainModule);
                                else continue;
                                if (!item.Applied) item.Detail = "请用新版工具重新应用下载补丁";
                            }
                            TypeDefinition ms0 = asm0.MainModule.GetType("PCL.ModSecret");
                            if (ms0 != null)
                            {
                                var mi0 = ms0.Methods.FirstOrDefault(x => x.Name == "UpdateStart" && x.Parameters.Count >= 1);
                                p7 = mi0 != null && mi0.HasBody && mi0.Body.Instructions.Count == 1
                                     && mi0.Body.Instructions[0].OpCode == Mono.Cecil.Cil.OpCodes.Ret;
                            }
                        }
                        finally { asm0.Dispose(); }
                    }
                    catch { }
                    if (!p7)
                        for (int i = 0; i < list.Count; i++)
                            if (list[i].Name == "禁用自更新")
                            {
                                list[i] = new PatchInfo("禁用自更新", "已手动恢复自动更新（P7 未应用）", false);
                                break;
                            }
                }
                return list;
            }

            try
            {
                var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(exe);
                var m = asm.MainModule;

                TypeDefinition pdi = m.GetType("PCL.PageDownloadInstall");
                bool p3 = false;
                if (pdi != null)
                {
                    var mi = pdi.Methods.FirstOrDefault(x => x.Name == "LoaderInit" && x.Parameters.Count == 0);
                    if (mi != null && mi.HasBody)
                        foreach (var ins in mi.Body.Instructions)
                            if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Ldsfld && ins.Operand.ToString().Contains("DlClientListLoader")) { p3 = true; break; }
                }
                list.Add(new PatchInfo("下载页加载器", "安装页改为加载 Mojang 官方版本列表（P3）", p3));

                bool pdl = false;
                TypeDefinition pdlT = m.GetType("PCL.PageDownloadLeft");
                if (pdlT != null)
                {
                    var ctor = pdlT.Methods.FirstOrDefault(x => x.Name == ".ctor");
                    if (ctor != null && ctor.HasBody)
                    {
                        bool hide = false;
                        var ins = ctor.Body.Instructions;
                        for (int i = 0; i + 2 < ins.Count; i++)
                            if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Callvirt && ins[i].Operand.ToString().Contains("get_ItemInstall") &&
                                ins[i + 1].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_2) { hide = true; break; }
                        pdl = !hide;
                    }
                }
                list.Add(new PatchInfo("下载页“安装”入口", "恢复左侧“安装（原版游戏）”页面项", pdl));

                bool p2 = false, p1 = false;
                TypeDefinition mm = m.GetType("PCL.ModModpack");
                if (mm != null)
                {
                    p2 = PackDispatchReady(m);
                    var mi0 = mm.Methods.FirstOrDefault(x => x.Name == "ModpackInstall" && x.Parameters.Count == 0);
                    if (mi0 != null && mi0.HasBody)
                        foreach (var ins in mi0.Body.Instructions)
                            if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Call && ins.Operand.ToString().Contains("Dialogs::SelectFile")) { p1 = true; break; }
                }
                list.Add(new PatchInfo("整合包安装调度", "恢复 CurseForge/HMCL/MMC/MCBBS/Modrinth 等 7 条安装链路（P2）", p2));
                list.Add(new PatchInfo("本地整合包安装", "恢复“安装整合包…”文件选择入口（P1）", p1));

                bool p6 = false;
                TypeDefinition prd = m.GetType("PCL.PageDownloadResourceDetail");
                if (prd != null)
                {
                    p6 = PackListReady(m);
                }
                list.Add(new PatchInfo("资源详情页一键安装", "整合包资源恢复“安装”按钮（P6）", p6));

                bool p5 = false;
                TypeDefinition pdm = m.GetType("PCL.PageDownloadModify");
                if (pdm != null)
                {
                    var mi = pdm.Methods.FirstOrDefault(x => x.Name == "LoadInstanceFinished");
                    if (mi != null && mi.HasBody)
                    {
                        p5 = true;
                        var ins = mi.Body.Instructions;
                        for (int i = 0; i + 2 < ins.Count; i++)
                            if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Callvirt && ins[i].Operand.ToString().Contains("get_CardMinecraft") &&
                                ins[i + 1].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_2) { p5 = false; break; }
                    }
                }
                list.Add(new PatchInfo("修改页 MC 版本卡片", "版本设置 → 修改 中显示 Minecraft 版本卡片（P5）", p5));

                bool psr = false;
                TypeDefinition psrT = m.GetType("PCL.PageSelectRight");
                if (psrT != null)
                {
                    psr = true;
                    foreach (var md in psrT.Methods)
                    {
                        if (md.HasBody == false) continue;
                        var ins = md.Body.Instructions;
                        for (int i = 0; i + 2 < ins.Count; i++)
                            if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Callvirt && ins[i].Operand.ToString().Contains("get_BtnEmptyDownload") &&
                                ins[i + 1].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_2) { psr = false; break; }
                        if (!psr) break;
                    }
                }
                list.Add(new PatchInfo("版本选择页下载按钮", "无版本时显示“下载”按钮", psr));

                bool pimd = false;
                TypeDefinition pimdT = m.GetType("PCL.PageInstanceModDisabled");
                if (pimdT != null)
                {
                    var mi = pimdT.Methods.FirstOrDefault(x => x.Name == "BtnDownload_Loaded");
                    pimd = mi != null && mi.HasBody && mi.Body.Instructions.Count > 0 && mi.Body.Instructions[0].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_0;
                }
                list.Add(new PatchInfo("实例禁用页下载按钮", "实例模组禁用页显示“下载模组”按钮", pimd));

                bool pll = false;
                TypeDefinition pllT = m.GetType("PCL.PageLaunchLeft");
                if (pllT != null)
                {
                    var mi = pllT.Methods.FirstOrDefault(x => x.Name == "RefreshButtonsUI");
                    if (mi != null && mi.HasBody)
                    {
                        var ins = mi.Body.Instructions;
                        for (int i = 0; i + 3 < ins.Count; i++)
                            if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Call && ins[i].Operand.ToString().Contains("get_McInstanceSelected") &&
                                ins[i + 2].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_2 && ins[i + 3].OpCode == Mono.Cecil.Cil.OpCodes.Stloc_0) { pll = true; break; }
                    }
                }
                list.Add(new PatchInfo("启动页“下载游戏”", "无实例时启动按钮显示“下载游戏”", pll));

                bool pr = false;
                TypeDefinition prT = m.GetType("PCL.PageResource");
                if (prT != null)
                {
                    var mi = prT.Methods.FirstOrDefault(x => x.Name == "set_PageType");
                    if (mi != null && mi.HasBody)
                        foreach (var ins in mi.Body.Instructions)
                            if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Ceq) { pr = true; break; }
                }
                list.Add(new PatchInfo("社区资源“安装整合包”", "资源页恢复“安装整合包”按钮", pr));

                bool p7 = false;
                TypeDefinition ms = m.GetType("PCL.ModSecret");
                if (ms != null)
                {
                    var mi = ms.Methods.FirstOrDefault(x => x.Name == "UpdateStart" && x.Parameters.Count >= 1);
                    p7 = mi != null && mi.HasBody && mi.Body.Instructions.Count == 1 && mi.Body.Instructions[0].OpCode == Mono.Cecil.Cil.OpCodes.Ret;
                }
                list.Add(new PatchInfo("禁用自更新", "避免补丁版被官方自动更新覆盖（P7）", p7));

                bool theme42 = false;
                TypeDefinition psu = m.GetType("PCL.PageSetupUI");
                if (psu != null)
                {
                    var ctor = psu.Methods.FirstOrDefault(x => x.Name == ".ctor" && x.Parameters.Count == 0);
                    if (ctor != null && ctor.HasBody)
                    {
                        bool hasTitle = false, hasTip = false, hasMove14 = false;
                        var tins = ctor.Body.Instructions;
                        foreach (var ins in tins)
                        {
                            if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Ldstr && (string)ins.Operand == "星空蓝") hasTitle = true;
                            if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Ldstr && (string)ins.Operand == "生命、宇宙以及一切的终极答案...") hasTip = true;
                        }
                        for (int i = 0; i + 3 < tins.Count; i++)
                        {
                            if (tins[i].OpCode == Mono.Cecil.Cil.OpCodes.Ldarg_0 &&
                                tins[i + 1].OpCode == Mono.Cecil.Cil.OpCodes.Callvirt && tins[i + 1].Operand != null && tins[i + 1].Operand.ToString().Contains("get_RadioLauncherTheme14") &&
                                tins[i + 2].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_1 &&
                                tins[i + 3].OpCode == Mono.Cecil.Cil.OpCodes.Call && tins[i + 3].Operand != null && tins[i + 3].Operand.ToString().Contains("Grid::SetColumn"))
                            { hasMove14 = true; break; }
                        }
                        theme42 = hasTitle && hasTip && hasMove14;
                    }
                }


                asm.Dispose();
            }
            catch (Exception ex)
            {
                AddAll(list, false, "读取失败：" + ex.Message);
            }

            // 文件与官方原版一字不差，就说明一个补丁都没打（逐项特征检测在新版上可能误判）
            try { if (IsOfficialBuild(exe)) foreach (var pi in list) pi.Applied = false; } catch { }
            return list;
        }

        private static void AddAll(List<PatchInfo> list, bool applied, string detail)
        {
            string[] names = { "下载页加载器", "下载页“安装”入口", "整合包安装调度", "本地整合包安装", "资源详情页一键安装",
                               "修改页 MC 版本卡片", "版本选择页下载按钮", "实例禁用页下载按钮", "启动页“下载游戏”",
                               "社区资源“安装整合包”", "禁用自更新" };
            foreach (string n in names) list.Add(new PatchInfo(n, detail, applied));
        }

        // ---------------- 应用补丁 ----------------
        public static string Apply(string exe, Action<string> log)
        {
            if (exe == null || !File.Exists(exe)) throw new Exception("未找到 PCL 主程序");
            string ver = VersionOf(exe);
            if (!VersionSupported(ver))
                throw new Exception("版本不受支持：" + (ver ?? "未知") + "（本工具支持 " + SupportedVersions + "）");
            if (Core.PclRunning()) throw new Exception("请先退出 PCL 再执行解锁");

            // 备份（仅在备份不存在时）
            string bak = Core.BackupPath(exe);

            // 记录当前是否已装双公钥：还原原版会把它一起冲掉，打完补丁后要补回去
            bool hadDual = Core.HasDualVerify(exe);

            // 已知原版哈希的版本直接比哈希；老版本没内置哈希时，退回逐项结构判断
            var before = GetStatus(exe);
            bool known = HasOfficialHash(ver);
            bool isOriginal = known && IsOfficialBuild(exe);

            if (!known && before.Count > 0 && before.All(x => x.Applied))
            {
                log("检测到 11 处补丁均已应用，无需重复操作。");
                return "全部补丁均已应用，无需重复操作。";
            }

            // 如果不是原版（备份存在且内容不同），先还原再重新打补丁，避免补丁叠加
            if (File.Exists(bak))
            {
                if (FileHash(exe) != FileHash(bak))
                {
                    log("检测到 PCL 主程序已被修改，先从原版备份还原再重新应用补丁…");
                    File.Copy(bak, exe, true);
                }
                else log("已存在原版备份：" + bak);
            }
            else
            {
                if (known && !isOriginal)
                    throw new Exception("当前 PCL（" + ver + "）已被修改过，但找不到这个版本的原版备份，无法安全叠加补丁。请重新下载一份原版 PCL 后再试。");
                if (!known && before.Any(x => x.Applied))
                    throw new Exception("检测到 PCL 已被修改，但没有原版备份，无法安全叠加补丁。请先从其他来源恢复原版 PCL 后再试。");
                File.Copy(exe, bak, false);
                log("已备份原版到：" + bak);
            }

            string tmp = exe + ".pcltools.tmp";
            if (File.Exists(tmp)) File.Delete(tmp);
            string depDir = null;
            try
            {
                depDir = ExtractDependencies(exe);
                log("已提取 PCL 内嵌依赖：" + Directory.GetFiles(depDir).Length + " 个");

                var resolver = new Mono.Cecil.DefaultAssemblyResolver();
                resolver.AddSearchDirectory(depDir);
                resolver.AddSearchDirectory(Path.GetDirectoryName(exe));
                string runtimeDir = System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory();
                resolver.AddSearchDirectory(runtimeDir);
                resolver.AddSearchDirectory(Path.Combine(runtimeDir, "WPF"));
                resolver.AddSearchDirectory(@"C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8");
                resolver.AddSearchDirectory(@"C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\Facades");

                var rp = new Mono.Cecil.ReaderParameters();
                rp.AssemblyResolver = resolver;
                rp.ReadingMode = Mono.Cecil.ReadingMode.Immediate;
                var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(exe, rp);
                var m = asm.MainModule;

                int done = 0;
                var failed = new List<string>();
                int stepNo = 0;
                Action<string, Action> step = delegate(string title, Action act)
                {
                    stepNo++;
                    string tag = "  [" + stepNo + "/11] " + title + "  ";
                    try { act(); done++; log(tag + "✓"); }
                    catch (Exception ex) { failed.Add(title + "（" + ex.Message + "）"); log(tag + "✗  " + ex.Message); }
                };
                step("下载页加载器 → Mojang 版本列表", delegate { PatchP3(m); });
                step("下载页“安装”入口", delegate { PatchPageDownloadLeft(m); });
                step("整合包安装调度（拖入与在线安装）", delegate { PatchP2(m); });
                step("本地整合包安装入口", delegate { PatchP1(m, depDir); });
                step("资源详情页一键安装", delegate { PatchP6(m); });
                step("修改页 MC 版本卡片", delegate { PatchP5(m); });
                step("版本选择页下载按钮", delegate { PatchPageSelectRight(m); });
                step("实例禁用页下载按钮", delegate { PatchPageInstanceModDisabled(m); });
                step("启动页“下载游戏”", delegate { PatchPageLaunchLeft(m); });
                step("社区资源“安装整合包”", delegate { PatchPageResource(m); });
                step("禁用自更新", delegate { PatchP7(m); });

                if (failed.Count > 0)
                    log("注意：有 " + failed.Count + " 处补丁不适配当前版本（" + ver + "），将跳过这些项继续写入：");
                foreach (string f in failed) log("  · " + f);

                // 原来装过双公钥的话，这里补回来（官方码与本机码都继续可用）
                if (hadDual)
                {
                    try
                    {
                        var mineKey = Core.LoadOrCreateKey();
                        if (PatchDualVerify(m, Core.OfficialPub, mineKey.PubB64))
                            log("  [保留] 双公钥校验（官方码 + 本机码）  ✓");
                        else
                            log("  [保留] 双公钥校验已存在  ✓");
                    }
                    catch (Exception ex) { log("  [保留] 双公钥校验恢复失败：" + ex.Message); }
                }


                Verify(m);
                log("写盘前校验通过（无悬空引用）");
                asm.Write(tmp);
                asm.Dispose();
                VerifyFileStructure(tmp, true);
                log("写盘后校验通过");
                File.Copy(tmp, exe, true);
                log("已写入：" + exe);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                try { if (depDir != null && Directory.Exists(depDir)) Directory.Delete(depDir, true); } catch { }
            }
            return "下载功能已解锁（共 11 处补丁）。请启动 PCL 检查：下载 → 安装 / 社区资源 → 整合包。";
        }

        private static string FileHash(string path)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var fs = File.OpenRead(path))
                return Convert.ToBase64String(sha.ComputeHash(fs));
        }

        public static string Restore(string exe, Action<string> log)
        {
            if (exe == null || !File.Exists(exe)) throw new Exception("未找到 PCL 主程序");
            if (Core.PclRunning()) throw new Exception("请先退出 PCL 再执行还原");
            string bak = Core.BackupPath(exe);
            if (!File.Exists(bak)) throw new Exception("没有找到备份文件：" + bak);
            File.Copy(bak, exe, true);
            log("已从备份还原：" + bak);
            return "已还原为原版 PCL。";
        }

        // ---------------- 只把星空蓝按钮加入 PCL 设置页 ----------------
        // ---------------- 双公钥：官方码与本机码同时可用 ----------------
        public static string ApplyDualVerify(string exe, string officialPub, string minePub)
        {
            if (exe == null || !File.Exists(exe)) throw new Exception("未找到 PCL 主程序");
            if (Core.PclRunning()) throw new Exception("请先退出 PCL 再操作");
            string bak = Core.BackupPath(exe);
            if (!File.Exists(bak)) File.Copy(exe, bak, false);
            string tmp = exe + ".pcltools.tmp";
            string depDir = null;
            try
            {
                depDir = ExtractDependencies(exe);
                var resolver = new Mono.Cecil.DefaultAssemblyResolver();
                resolver.AddSearchDirectory(depDir);
                resolver.AddSearchDirectory(Path.GetDirectoryName(exe));
                string rt = System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory();
                resolver.AddSearchDirectory(rt);
                resolver.AddSearchDirectory(Path.Combine(rt, "WPF"));
                var rp = new Mono.Cecil.ReaderParameters();
                rp.AssemblyResolver = resolver;
                rp.ReadingMode = Mono.Cecil.ReadingMode.Immediate;
                var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(exe, rp);
                var mod = asm.MainModule;
                bool patched = PatchDualVerify(mod, officialPub, minePub);
                Verify(mod);
                asm.Write(tmp);
                asm.Dispose();
                VerifyFileStructure(tmp);
                File.Copy(tmp, exe, true);
                return patched
                    ? "已安装双公钥：官方土豆码与本机签发的土豆码都会被接受（原程序备份在 backup\\）"
                    : "双公钥已经存在，无需重复操作";
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                try { if (depDir != null && Directory.Exists(depDir)) Directory.Delete(depDir, true); } catch { }
            }
        }

        private static bool PatchDualVerify(Mono.Cecil.ModuleDefinition mod, string officialPub, string minePub)
        {
            if (mod.GetType("PCL.DualVerify") != null) return false;
            var t = GetType(mod, "PCL.ModSecret");
            Mono.Cecil.MethodDefinition md = null;
            foreach (var x in t.Methods) { if (x.Name == "CheckPotatoCode") { md = x; break; } }
            if (md == null) throw new Exception("未找到 CheckPotatoCode 方法（PCL 版本可能已变化）");

            var ins = md.Body.Instructions;
            Mono.Cecil.Cil.Instruction ldstr = null, call = null;
            for (int i = 1; i < ins.Count; i++)
            {
                if (ins[i].OpCode != Mono.Cecil.Cil.OpCodes.Call || ins[i].Operand == null) continue;
                if (ins[i].Operand.ToString().IndexOf("EcdsaVerify", StringComparison.Ordinal) < 0) continue;
                if (ins[i - 1].OpCode != Mono.Cecil.Cil.OpCodes.Ldstr) continue;
                if ((ins[i - 1].Operand as string) == officialPub) { ldstr = ins[i - 1]; call = ins[i]; break; }
            }
            if (call == null) throw new Exception("没找到内置公钥的验签调用（PCL 版本可能已变化）");
            var verifyRef = (Mono.Cecil.MethodReference)call.Operand;

            // 新增 PCL.DualVerify.Check(string msg, string sig)：先官方，失败再本机
            var nt = new Mono.Cecil.TypeDefinition("PCL", "DualVerify",
                Mono.Cecil.TypeAttributes.Public | Mono.Cecil.TypeAttributes.Abstract | Mono.Cecil.TypeAttributes.Sealed,
                mod.TypeSystem.Object);
            mod.Types.Add(nt);
            var nm = new Mono.Cecil.MethodDefinition("Check",
                Mono.Cecil.MethodAttributes.Public | Mono.Cecil.MethodAttributes.Static | Mono.Cecil.MethodAttributes.HideBySig,
                mod.TypeSystem.Void);
            nm.Parameters.Add(new Mono.Cecil.ParameterDefinition("msg", Mono.Cecil.ParameterAttributes.None, mod.TypeSystem.String));
            nm.Parameters.Add(new Mono.Cecil.ParameterDefinition("sig", Mono.Cecil.ParameterAttributes.None, mod.TypeSystem.String));
            nt.Methods.Add(nm);

            var nil = nm.Body.GetILProcessor();
            var ret = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ret);
            var a0 = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0);
            var a1 = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1);
            var ldOff = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldstr, officialPub);
            var callOff = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, verifyRef);
            var leave1 = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Leave, ret);
            var popx = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Pop);
            var b0 = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0);
            var b1 = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1);
            var ldMine = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldstr, minePub);
            var callMine = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, verifyRef);
            var leave2 = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Leave, ret);
            nil.Append(a0); nil.Append(a1); nil.Append(ldOff); nil.Append(callOff); nil.Append(leave1);
            nil.Append(popx); nil.Append(b0); nil.Append(b1); nil.Append(ldMine); nil.Append(callMine); nil.Append(leave2);
            nil.Append(ret);

            var eh = new Mono.Cecil.Cil.ExceptionHandler(Mono.Cecil.Cil.ExceptionHandlerType.Catch);
            eh.TryStart = a0;
            eh.TryEnd = popx;
            eh.HandlerStart = popx;
            eh.HandlerEnd = ret;
            eh.CatchType = mod.ImportReference(typeof(System.Security.SecurityException));
            nm.Body.ExceptionHandlers.Add(eh);
            nm.Body.InitLocals = false;

            // 调用点：删掉 ldstr 官方公钥，把 call 换成本地方法
            var mil = md.Body.GetILProcessor();
            mil.Replace(call, Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, nm));
            mil.Remove(ldstr);
            return true;
        }

        public static string ApplyThemeButton(string exe, Action<string> log)
        {
            if (exe == null || !File.Exists(exe)) throw new Exception("未找到 PCL 主程序");
            string ver = VersionOf(exe);
            if (!VersionSupported(ver)) throw new Exception("版本不受支持：" + (ver ?? "未知") + "（本工具支持 " + SupportedVersions + "）");
            if (Core.PclRunning()) throw new Exception("请先退出 PCL 再执行");

            string bak = Core.BackupPath(exe);
            if (!File.Exists(bak))
            {
                File.Copy(exe, bak, false);
                log("已备份原版到：" + bak);
            }
            else log("已存在备份：" + bak + "（不覆盖）");

            string tmp = exe + ".pcltools.tmp";
            if (File.Exists(tmp)) File.Delete(tmp);
            string depDir = null;
            try
            {
                depDir = ExtractDependencies(exe);
                var resolver = new Mono.Cecil.DefaultAssemblyResolver();
                resolver.AddSearchDirectory(depDir);
                resolver.AddSearchDirectory(Path.GetDirectoryName(exe));
                string runtimeDir = System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory();
                resolver.AddSearchDirectory(runtimeDir);
                resolver.AddSearchDirectory(Path.Combine(runtimeDir, "WPF"));
                var rp = new Mono.Cecil.ReaderParameters();
                rp.AssemblyResolver = resolver;
                rp.ReadingMode = Mono.Cecil.ReadingMode.Immediate;
                var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(exe, rp);
                PatchTheme42(asm.MainModule);
                Verify(asm.MainModule);
                asm.Write(tmp);
                asm.Dispose();
                VerifyTheme42File(tmp);
                File.Copy(tmp, exe, true);
                log("已写入：" + exe);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                try { if (depDir != null && Directory.Exists(depDir)) Directory.Delete(depDir, true); } catch { }
            }
            return "星空蓝按钮已加入 PCL 设置页。重启 PCL 后：设置 → 个性化 → 主题列表最后一行即为“星空蓝”。";
        }

        private static void VerifyTheme42File(string path)
        {
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(path);
            var psu = asm.MainModule.GetType("PCL.PageSetupUI");
            bool ok = false;
            if (psu != null)
            {
                var ctor = psu.Methods.FirstOrDefault(x => x.Name == ".ctor" && x.Parameters.Count == 0);
                if (ctor != null && ctor.HasBody)
                    foreach (var ins in ctor.Body.Instructions)
                        if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Ldstr && (string)ins.Operand == "星空蓝") { ok = true; break; }
            }
            asm.Dispose();
            if (!ok) throw new Exception("复检失败：星空蓝按钮未写入");
        }

        // ---------------- 单独撤销：从备份恢复某个原版方法 ----------------
        public static string RestoreUpdate(string exe, Action<string> log)
        {
            return RestoreSingle(exe, log, delegate(ModuleDefinition cur, ModuleDefinition bak)
            {
                RestoreMethodFromBackup(cur, bak, "PCL.ModSecret", "UpdateStart", -1);
            }, "自动更新已恢复（撤销补丁 P7）。重启 PCL 后，“检查更新”与官方更新推送会重新生效。注意：这也会让补丁版被官方更新覆盖。");
        }

        public static string HideTheme42(string exe, Action<string> log)
        {
            return RestoreSingle(exe, log, delegate(ModuleDefinition cur, ModuleDefinition bak)
            {
                RestoreMethodFromBackup(cur, bak, "PCL.PageSetupUI", ".ctor", 0);
            }, "星空蓝按钮已移除。重启 PCL 后，设置 → 个性化 的主题列表恢复为 15 个按钮。");
        }

        private static string RestoreSingle(string exe, Action<string> log,
            Action<Mono.Cecil.ModuleDefinition, Mono.Cecil.ModuleDefinition> restore, string done)
        {
            if (exe == null || !File.Exists(exe)) throw new Exception("未找到 PCL 主程序");
            if (Core.PclRunning()) throw new Exception("请先退出 PCL 再执行");
            string bak = Core.BackupPath(exe);
            if (!File.Exists(bak)) throw new Exception("没有找到原版备份：" + bak + "（无法从备份恢复原方法）");

            string tmp = exe + ".pcltools.tmp";
            if (File.Exists(tmp)) File.Delete(tmp);
            string depDir = null;
            try
            {
                depDir = ExtractDependencies(exe);
                var resolver = new Mono.Cecil.DefaultAssemblyResolver();
                resolver.AddSearchDirectory(depDir);
                resolver.AddSearchDirectory(Path.GetDirectoryName(exe));
                string runtimeDir = System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory();
                resolver.AddSearchDirectory(runtimeDir);
                resolver.AddSearchDirectory(Path.Combine(runtimeDir, "WPF"));
                var rp = new Mono.Cecil.ReaderParameters();
                rp.AssemblyResolver = resolver;
                rp.ReadingMode = Mono.Cecil.ReadingMode.Immediate;
                var curAsm = Mono.Cecil.AssemblyDefinition.ReadAssembly(exe, rp);
                var bakAsm = Mono.Cecil.AssemblyDefinition.ReadAssembly(bak, new Mono.Cecil.ReaderParameters { ReadingMode = Mono.Cecil.ReadingMode.Deferred });
                try
                {
                    restore(curAsm.MainModule, bakAsm.MainModule);
                    Verify(curAsm.MainModule);
                    curAsm.Write(tmp);
                }
                finally
                {
                    curAsm.Dispose();
                    bakAsm.Dispose();
                }
                File.Copy(tmp, exe, true);
                log("已写入：" + exe);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                try { if (depDir != null && Directory.Exists(depDir)) Directory.Delete(depDir, true); } catch { }
            }
            return done;
        }

        private static void RestoreMethodFromBackup(Mono.Cecil.ModuleDefinition cur, Mono.Cecil.ModuleDefinition backup,
            string typeName, string methodName, int paramCount)
        {
            var bakType = backup.GetType(typeName);
            if (bakType == null) throw new Exception("备份中未找到类型：" + typeName);
            var curMethod = GetMethod(GetType(cur, typeName), methodName, paramCount);
            var bakMethod = GetMethod(bakType, methodName, paramCount);
            if (!bakMethod.HasBody) throw new Exception("备份方法没有方法体：" + typeName + "." + methodName);
            if (curMethod.Parameters.Count != bakMethod.Parameters.Count)
                throw new Exception("备份里的 " + typeName + "." + methodName + " 有 " + bakMethod.Parameters.Count +
                    " 个参数，当前程序是 " + curMethod.Parameters.Count + " 个 —— 备份与当前 PCL 版本不一致，无法从备份恢复这个方法。");

            var src = bakMethod.Body;
            var body = new Mono.Cecil.Cil.MethodBody(curMethod);
            body.InitLocals = src.InitLocals;
            body.MaxStackSize = src.MaxStackSize;
            foreach (var v in src.Variables)
                body.Variables.Add(new Mono.Cecil.Cil.VariableDefinition(cur.ImportReference(v.VariableType)));

            var map = new Dictionary<Mono.Cecil.Cil.Instruction, Mono.Cecil.Cil.Instruction>();
            foreach (var ins in src.Instructions)
            {
                var ni = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Nop);
                ni.OpCode = ins.OpCode;
                map[ins] = ni;
                body.Instructions.Add(ni);
            }
            foreach (var ins in src.Instructions)
            {
                var ni = map[ins];
                object op = ins.Operand;
                if (op == null) { ni.Operand = null; continue; }
                if (op is Mono.Cecil.Cil.Instruction) ni.Operand = map[(Mono.Cecil.Cil.Instruction)op];
                else if (op is Mono.Cecil.Cil.Instruction[])
                {
                    var arr = (Mono.Cecil.Cil.Instruction[])op;
                    var na = new Mono.Cecil.Cil.Instruction[arr.Length];
                    for (int i = 0; i < arr.Length; i++) na[i] = map[arr[i]];
                    ni.Operand = na;
                }
                else if (op is Mono.Cecil.MethodReference) ni.Operand = cur.ImportReference((Mono.Cecil.MethodReference)op);
                else if (op is Mono.Cecil.FieldReference) ni.Operand = cur.ImportReference((Mono.Cecil.FieldReference)op);
                else if (op is Mono.Cecil.TypeReference) ni.Operand = cur.ImportReference((Mono.Cecil.TypeReference)op);
                else ni.Operand = op;
            }
            foreach (var eh in src.ExceptionHandlers)
            {
                var neh = new Mono.Cecil.Cil.ExceptionHandler(eh.HandlerType);
                if (eh.CatchType != null) neh.CatchType = cur.ImportReference(eh.CatchType);
                neh.TryStart = eh.TryStart != null ? map[eh.TryStart] : null;
                neh.TryEnd = eh.TryEnd != null ? map[eh.TryEnd] : null;
                neh.HandlerStart = eh.HandlerStart != null ? map[eh.HandlerStart] : null;
                neh.HandlerEnd = eh.HandlerEnd != null ? map[eh.HandlerEnd] : null;
                neh.FilterStart = eh.FilterStart != null ? map[eh.FilterStart] : null;
                body.ExceptionHandlers.Add(neh);
            }
            curMethod.Body = body;
        }

        // ---------------- 依赖提取 ----------------
        private static string ExtractDependencies(string exe)
        {
            string dir = Path.Combine(Path.GetTempPath(), "pcltools_deps_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            byte[] data;
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(exe);
            try
            {
                var res = asm.MainModule.Resources.OfType<Mono.Cecil.EmbeddedResource>().FirstOrDefault(r => r.Name == "PCL.Resources.resources");
                if (res == null) throw new Exception("找不到 PCL.Resources.resources（版本结构可能已变化）");
                data = res.GetResourceData();
            }
            finally
            {
                asm.Dispose();
            }
            using (var ms = new MemoryStream(data))
            using (var rr = new System.Resources.ResourceReader(ms))
            {
                foreach (System.Collections.DictionaryEntry e in rr)
                {
                    var bytes = e.Value as byte[];
                    if (bytes != null) File.WriteAllBytes(Path.Combine(dir, e.Key + ".dll"), bytes);
                }
            }
            return dir;
        }

        // ---------------- 单处补丁 ----------------
        private static TypeDefinition GetType(Mono.Cecil.ModuleDefinition m, string name)
        {
            var t = m.GetType(name);
            if (t == null) throw new Exception("类型未找到：" + name);
            return t;
        }

        private static Mono.Cecil.MethodDefinition GetMethod(TypeDefinition t, string name, int paramCount)
        {
            var list = (paramCount < 0
                ? t.Methods.Where(x => x.Name == name)
                : t.Methods.Where(x => x.Name == name && x.Parameters.Count == paramCount)).ToList();
            if (list.Count != 1)
                throw new Exception("方法定位失败：" + t.FullName + "." + name +
                    (paramCount < 0 ? "" : "/" + paramCount) + " = " + list.Count);
            return list[0];
        }

        private static Mono.Cecil.Cil.Instruction I4(int v)
        {
            switch (v)
            {
                case 0: return Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0);
                case 1: return Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_1);
                case 2: return Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_2);
                default: return Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4, v);
            }
        }

        private static bool Match(Mono.Cecil.Cil.Instruction ins, Mono.Cecil.Cil.OpCode code, string contains)
        {
            return ins.OpCode == code && ins.Operand != null &&
                   ins.Operand.ToString().IndexOf(contains, StringComparison.Ordinal) >= 0;
        }

        private static void PatchP3(Mono.Cecil.ModuleDefinition m)
        {
            var dl = GetType(m, "PCL.ModDownload").Fields.First(x => x.Name == "DlClientListLoader");
            var mi = GetMethod(GetType(m, "PCL.PageDownloadInstall"), "LoaderInit", 0);
            var ins = mi.Body.Instructions;
            int start = -1;
            for (int i = 0; i < ins.Count; i++)
                if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Ldstr && (string)ins[i].Operand == "关闭下载") { start = i; break; }
            if (start < 0) throw new Exception("P3：未找到“关闭下载”标记");
            int end = -1;
            for (int i = start; i < ins.Count; i++)
            {
                if (ins[i].OpCode != Mono.Cecil.Cil.OpCodes.Newobj) continue;
                var mr = ins[i].Operand as Mono.Cecil.MethodReference;
                if (mr != null && mr.Name == ".ctor" && mr.DeclaringType.Name.IndexOf("LoaderTask", StringComparison.Ordinal) >= 0) { end = i; break; }
            }
            if (end < 0) throw new Exception("P3：假加载器构造未找到");
            bool hasInit = false;
            for (int i = end + 1; i < Math.Min(end + 12, ins.Count); i++)
                if (ins[i].Operand != null && ins[i].Operand.ToString().Contains("PageLoaderInit")) { hasInit = true; break; }
            if (!hasInit) throw new Exception("P3：PageLoaderInit 结构异常");
            mi.Body.MaxStackSize = 10;
            for (int i = end; i >= start; i--) ins.RemoveAt(i);
            ins.Insert(start, Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldsfld, dl));
        }

        private static void PatchP5(Mono.Cecil.ModuleDefinition m)
        {
            int found = 0;
            foreach (var md in GetType(m, "PCL.PageDownloadModify").Methods)
            {
                if (!md.HasBody) continue;
                var ins = md.Body.Instructions;
                for (int i = 0; i + 2 < ins.Count; i++)
                {
                    if (Match(ins[i], Mono.Cecil.Cil.OpCodes.Callvirt, "get_CardMinecraft") &&
                        ins[i + 1].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_2 &&
                        Match(ins[i + 2], Mono.Cecil.Cil.OpCodes.Callvirt, "set_Visibility"))
                    {
                        ins[i + 1].OpCode = Mono.Cecil.Cil.OpCodes.Ldc_I4_0;
                        ins[i + 1].Operand = null;
                        found++;
                    }
                }
            }
            if (found == 1) return;
            // 2.99.1.1 起 PCL 自己就按条件显示这张卡片（CardMinecraft 非空即可见），无需再补
            foreach (var md in GetType(m, "PCL.PageDownloadModify").Methods)
            {
                if (!md.HasBody) continue;
                foreach (var x in md.Body.Instructions)
                    if (Match(x, Mono.Cecil.Cil.OpCodes.Callvirt, "get_CardMinecraft") ||
                        Match(x, Mono.Cecil.Cil.OpCodes.Call, "get_CardMinecraft")) return;
            }
            throw new Exception("P5：预期 1 处，找到 " + found);
        }

        private static bool PackDispatchReady(ModuleDefinition m)
        {
            var t = m.GetType("PCL.ModModpack");
            var f = t == null ? null : t.Methods.FirstOrDefault(x => x.Name == "ModpackInstall" && x.Parameters.Count == 3);
            if (f == null || !f.HasBody) return false;
            var il = f.Body.Instructions;
            return il.Any(x => x.OpCode == OpCodes.Switch)
                && il.Any(x => Match(x, OpCodes.Call, "ModModpack::InstallPackModrinth("))
                && il.Any(x => Match(x, OpCodes.Call, "ModModpack::InstallPackCurseForge("))
                && !il.Any(x => Match(x, OpCodes.Ldstr, "不再提供 MC 下载功能"));
        }

        // VB 会生成一个参数转换委托，将版本行点击转给 Install_Click。
        private static bool IsInstallHandler(Instruction x)
        {
            var handler = x.Operand as MethodDefinition;
            return x.OpCode == OpCodes.Ldftn && handler != null &&
                (handler.Name == "Install_Click" || (handler.HasBody &&
                 handler.Body.Instructions.Any(y => Match(y, OpCodes.Call, "PageDownloadResourceDetail::Install_Click("))));
        }

        private static bool PackListReady(ModuleDefinition m)
        {
            var t = m.GetType("PCL.PageDownloadResourceDetail");
            var f = t == null ? null : t.Methods.FirstOrDefault(x => x.Name == "InitializeStackResourceVersions");
            if (f == null || !f.HasBody) return false;
            var il = f.Body.Instructions;
            return il.Any(IsInstallHandler) && il.Any(x => Match(x, OpCodes.Ldftn, "::Save_Click("))
                && !il.Any(x => Match(x, OpCodes.Call, "ModSecret::get_HasDeveloperKey("));
        }

        private static void ClearInstructions(Instruction first, int count)
        {
            for (int i = 0; i < count; i++, first = first.Next)
            {
                first.OpCode = OpCodes.Nop;
                first.Operand = null;
            }
        }

        private static void PatchP6(Mono.Cecil.ModuleDefinition m)
        {
            var prd = GetType(m, "PCL.PageDownloadResourceDetail");
            var init = prd.Methods.First(x => x.Name == "InitializeStackResourceVersions");
            var install = prd.Methods.First(x => x.Name == "Install_Click");
            var save = prd.Methods.First(x => x.Name == "Save_Click");
            var trf = prd.Fields.First(x => x.Name == "TargetResourceType");
            var clickEh = GetType(m, "PCL.MyListItem").NestedTypes.First(x => x.Name == "ClickEventHandler");
            var iconEh = GetType(m, "PCL.MyIconButton").NestedTypes.First(x => x.Name == "ClickEventHandler");
            var clickCtor = clickEh.Methods.First(x => x.Name == ".ctor");
            var iconCtor = iconEh.Methods.First(x => x.Name == ".ctor");

            var ins = init.Body.Instructions;
            // 新版已内置两种行模板。保留资源类型判断、安装委托、另存图标和原有循环。
            for (int i = 0; i + 14 < ins.Count; i++)
            {
                if (!Match(ins[i], OpCodes.Call, "ModSecret::get_HasDeveloperKey(")) continue;
                if ((ins[i+1].OpCode.Code != Code.Brfalse_S && ins[i+1].OpCode.Code != Code.Brfalse) ||
                    ins[i+2].OpCode != OpCodes.Ldarg_0 || ins[i+3].Operand != trf ||
                    ins[i+4].OpCode != OpCodes.Ldc_I4_2 ||
                    (ins[i+5].OpCode.Code != Code.Bne_Un_S && ins[i+5].OpCode.Code != Code.Bne_Un) ||
                    ins[i+1].Operand != ins[i+5].Operand || !IsInstallHandler(ins[i+10]) ||
                    ins[i+13].Operand != save)
                    throw new Exception("P6：整合包版本行模板不匹配");
                ClearInstructions(ins[i], 2);
                return;
            }

            // 老版本没有安装行模板，需要构造双委托。
            int blockStart = -1, blockEnd = -1;
            Mono.Cecil.MethodReference childrenOp = null, toListOp = null, addOp = null;
            for (int i = 0; i + 8 < ins.Count; i++)
            {
                if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Ldarg_1 && Match(ins[i + 1], Mono.Cecil.Cil.OpCodes.Callvirt, "Panel::get_Children"))
                {
                    for (int j = i + 2; j < Math.Min(i + 24, ins.Count - 2); j++)
                    {
                        if (ins[j].Operand != null && ins[j].Operand.ToString().Contains("ResourceVersion::ToListItem") &&
                            ins[j + 1].Operand != null && ins[j + 1].Operand.ToString().Contains("UIElementCollection::Add") &&
                            ins[j + 2].OpCode == Mono.Cecil.Cil.OpCodes.Pop)
                        {
                            blockStart = i; blockEnd = j + 2;
                            childrenOp = (Mono.Cecil.MethodReference)ins[i + 1].Operand;
                            toListOp = (Mono.Cecil.MethodReference)ins[j].Operand;
                            addOp = (Mono.Cecil.MethodReference)ins[j + 1].Operand;
                            break;
                        }
                    }
                    if (blockStart >= 0) break;
                }
            }
            if (blockStart < 0) throw new Exception("P6：目标指令块未找到");
            var verLocal = ins[blockStart + 2];
            var dupLocal = (Mono.Cecil.Cil.Instruction)null;
            for (int k = blockEnd - 1; k >= blockEnd - 4 && k >= 0; k--)
                if (ins[k].OpCode.Name.StartsWith("ldloc")) { dupLocal = ins[k]; break; }
            if (dupLocal == null) throw new Exception("P6：HasDuplicates 局部变量未找到");
            var after = ins[blockEnd + 1];
            var originalStart = ins[blockStart];

            var nb = new List<Mono.Cecil.Cil.Instruction>();
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldfld, trf));
            nb.Add(I4(2));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Bne_Un, originalStart));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, childrenOp));
            nb.Add(CloneLocal(verLocal));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldftn, install));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Newobj, clickCtor));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldftn, save));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Newobj, iconCtor));
            nb.Add(CloneLocal(dupLocal));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, toListOp));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, addOp));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Pop));
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Br, after));

            // P6 会使跨过新增代码的短跳转超出 sbyte 范围。Cecil 写盘时不会自动扩展，
            // 且扩展一条跳转也可能使另一条越界，因此统一展开本方法的短分支。
            foreach (var instruction in ins)
                if (instruction.OpCode.OperandType == OperandType.ShortInlineBrTarget)
                    instruction.OpCode = LongBranch(instruction.OpCode);

            init.Body.MaxStackSize = 8;
            int idx = blockStart;
            foreach (var x in nb) ins.Insert(idx++, x);
        }

        private static OpCode LongBranch(OpCode opcode)
        {
            switch (opcode.Code)
            {
                case Code.Br_S: return OpCodes.Br;
                case Code.Brfalse_S: return OpCodes.Brfalse;
                case Code.Brtrue_S: return OpCodes.Brtrue;
                case Code.Beq_S: return OpCodes.Beq;
                case Code.Bge_S: return OpCodes.Bge;
                case Code.Bgt_S: return OpCodes.Bgt;
                case Code.Ble_S: return OpCodes.Ble;
                case Code.Blt_S: return OpCodes.Blt;
                case Code.Bne_Un_S: return OpCodes.Bne_Un;
                case Code.Bge_Un_S: return OpCodes.Bge_Un;
                case Code.Bgt_Un_S: return OpCodes.Bgt_Un;
                case Code.Ble_Un_S: return OpCodes.Ble_Un;
                case Code.Blt_Un_S: return OpCodes.Blt_Un;
                case Code.Leave_S: return OpCodes.Leave;
                default: throw new InvalidOperationException("P6：未知短跳转 " + opcode);
            }
        }

        private static Mono.Cecil.Cil.Instruction CloneLocal(Mono.Cecil.Cil.Instruction src)
        {
            if (src.OpCode == Mono.Cecil.Cil.OpCodes.Ldloc_0) return Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc_0);
            if (src.OpCode == Mono.Cecil.Cil.OpCodes.Ldloc_1) return Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc_1);
            if (src.OpCode == Mono.Cecil.Cil.OpCodes.Ldloc_2) return Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc_2);
            if (src.OpCode == Mono.Cecil.Cil.OpCodes.Ldloc_3) return Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc_3);
            if (src.OpCode == Mono.Cecil.Cil.OpCodes.Ldloc_S) return Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc_S, (Mono.Cecil.Cil.VariableDefinition)src.Operand);
            if (src.OpCode == Mono.Cecil.Cil.OpCodes.Ldloc) return Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, (Mono.Cecil.Cil.VariableDefinition)src.Operand);
            throw new Exception("CloneLocal 不支持：" + src.OpCode);
        }

        private static void PatchP2(Mono.Cecil.ModuleDefinition m)
        {
            var mm = GetType(m, "PCL.ModModpack");
            var mi3 = GetMethod(mm, "ModpackInstall", 3);
            var body = mi3.Body;
            var ins = body.Instructions;

            // 2.99.2 仍保留完整的格式分派。只处理辨认压缩包之后、switch 之前的固定异常，
            // 保留损坏文件、重复实例、格式错误等所有原有检查。
            for (int i = 0; i + 6 < ins.Count; i++)
            {
                if (!Match(ins[i+2], OpCodes.Ldstr, "不再提供 MC 下载功能")) continue;
                if (!Match(ins[i], OpCodes.Call, "ModSecret::get_HasDeveloperKey(") ||
                    (ins[i+1].OpCode.Code != Code.Brtrue_S && ins[i+1].OpCode.Code != Code.Brtrue) ||
                    ins[i+1].Operand != ins[i+5] || !Match(ins[i+3], OpCodes.Newobj, "System.Exception::.ctor(System.String)") ||
                    ins[i+4].OpCode != OpCodes.Throw || !ins[i+5].OpCode.Name.StartsWith("ldloc") ||
                    ins[i+6].OpCode != OpCodes.Switch)
                    throw new Exception("P2：整合包安装调度结构不匹配");
                ClearInstructions(ins[i], 5);
                return;
            }

            int thrIdx = -1;
            for (int i = 0; i + 2 < ins.Count; i++)
                if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Ldstr && ((string)ins[i].Operand).Contains("法律法规") &&
                    ins[i + 1].OpCode == Mono.Cecil.Cil.OpCodes.Newobj && ins[i + 2].OpCode == Mono.Cecil.Cil.OpCodes.Throw) { thrIdx = i; break; }
            if (thrIdx < 0)
            {
                if (!PackDispatchReady(m)) throw new Exception("P2：找不到可用的整合包安装调度");
                return;
            }

            Mono.Cecil.MethodReference logInfo = null;
            foreach (var x in ins)
                if (x.OpCode == Mono.Cecil.Cil.OpCodes.Call && x.Operand != null &&
                    x.Operand.ToString().Contains("Logger::Info(System.String,MeloongCore.LogBehavior,System.String)"))
                { logInfo = (Mono.Cecil.MethodReference)x.Operand; break; }
            if (logInfo == null) throw new Exception("P2：Logger.Info 引用未找到");
            if (!body.Variables[1].VariableType.FullName.Contains("ZipArchive")) throw new Exception("P2：局部变量布局异常");
            if (body.Variables[4].VariableType.FullName != "System.Int32") throw new Exception("P2：局部变量布局异常");

            Mono.Cecil.Cil.Instruction leaveTarget = null;
            int efIdx = -1;
            for (int i = thrIdx + 2; i < ins.Count; i++)
                if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Endfinally) { efIdx = i; break; }
            if (efIdx < 0) throw new Exception("P2：endfinally 未找到");
            if (efIdx + 1 < ins.Count) leaveTarget = ins[efIdx + 1];
            else
            {
                var a = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[0]);
                var b = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ret);
                ins.Add(a); ins.Add(b);
                leaveTarget = a;
            }

            var methods = new Dictionary<string, Mono.Cecil.MethodDefinition>();
            foreach (string nm in new[] { "InstallPackCurseForge", "InstallPackHMCL", "InstallPackMMC", "InstallPackMCBBS", "InstallPackModrinth", "InstallPackLauncherPack", "InstallPackCompress" })
                methods[nm] = mm.Methods.First(x => x.Name == nm);

            Func<string, List<Mono.Cecil.Cil.Instruction>> build = delegate(string logMsg)
            {
                var l = new List<Mono.Cecil.Cil.Instruction>();
                l.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldstr, logMsg));
                l.Add(I4(0));
                l.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldstr, @"E:\Projects\PCL\本体代码\Plain Craft Launcher 2\Modules\Minecraft\ModModpack.vb"));
                l.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, logInfo));
                return l;
            };

            var caseD = build("整合包种类：未能识别，假定为压缩包");
            caseD.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            caseD.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[1]));
            caseD.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, methods["InstallPackCompress"]));
            caseD.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Stloc, body.Variables[0]));
            caseD.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Leave, leaveTarget));

            var case0 = build("整合包种类：CurseForge");
            case0.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            case0.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[1]));
            case0.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[2]));
            case0.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1));
            case0.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_2));
            case0.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, methods["InstallPackCurseForge"]));
            case0.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Stloc, body.Variables[0]));
            case0.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Leave, leaveTarget));

            var case1 = build("整合包种类：HMCL");
            case1.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            case1.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[1]));
            case1.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[2]));
            case1.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, methods["InstallPackHMCL"]));
            case1.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Stloc, body.Variables[0]));
            case1.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Leave, leaveTarget));

            var case2 = build("整合包种类：MMC");
            case2.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            case2.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[1]));
            case2.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[2]));
            case2.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, methods["InstallPackMMC"]));
            case2.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Stloc, body.Variables[0]));
            case2.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Leave, leaveTarget));

            var case3 = build("整合包种类：MCBBS");
            case3.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            case3.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[1]));
            case3.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[2]));
            case3.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1));
            case3.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, methods["InstallPackMCBBS"]));
            case3.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Stloc, body.Variables[0]));
            case3.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Leave, leaveTarget));

            var case4 = build("整合包种类：Modrinth");
            case4.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            case4.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[1]));
            case4.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[2]));
            case4.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1));
            case4.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_2));
            case4.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, methods["InstallPackModrinth"]));
            case4.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Stloc, body.Variables[0]));
            case4.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Leave, leaveTarget));

            var case9 = build("整合包种类：带启动器的压缩包");
            case9.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            case9.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[1]));
            case9.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[2]));
            case9.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, methods["InstallPackLauncherPack"]));
            case9.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Stloc, body.Variables[0]));
            case9.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Leave, leaveTarget));

            var nb = new List<Mono.Cecil.Cil.Instruction>();
            nb.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, body.Variables[4]));
            var switchIns = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Switch, new Mono.Cecil.Cil.Instruction[] { case0[0], case1[0], case2[0], case3[0], case4[0], caseD[0], caseD[0], caseD[0], caseD[0], case9[0] });
            nb.Add(switchIns);
            foreach (var l in new[] { caseD, case0, case1, case2, case3, case4, case9 }) nb.AddRange(l);

            ins[thrIdx].OpCode = nb[0].OpCode; ins[thrIdx].Operand = nb[0].Operand;
            ins[thrIdx + 1].OpCode = nb[1].OpCode; ins[thrIdx + 1].Operand = nb[1].Operand;
            ins[thrIdx + 2].OpCode = nb[2].OpCode; ins[thrIdx + 2].Operand = nb[2].Operand;
            int at = thrIdx + 3;
            for (int k = 3; k < nb.Count; k++) ins.Insert(at++, nb[k]);

            Func<string, Mono.Cecil.Cil.Instruction> findCase = delegate(string msg)
            {
                foreach (var x in ins)
                    if (x.OpCode == Mono.Cecil.Cil.OpCodes.Ldstr && (string)x.Operand == msg) return x;
                throw new Exception("P2：case 标记未找到 " + msg);
            };
            var tCF = findCase("整合包种类：CurseForge");
            var tHMCL = findCase("整合包种类：HMCL");
            var tMMC = findCase("整合包种类：MMC");
            var tMCBBS = findCase("整合包种类：MCBBS");
            var tModrinth = findCase("整合包种类：Modrinth");
            var tLauncher = findCase("整合包种类：带启动器的压缩包");
            var tDefault = findCase("整合包种类：未能识别，假定为压缩包");
            switchIns.Operand = new Mono.Cecil.Cil.Instruction[] { tCF, tHMCL, tMMC, tMCBBS, tModrinth, tDefault, tDefault, tDefault, tDefault, tLauncher };
            body.MaxStackSize = 12;
            ins[thrIdx + 1].Operand = switchIns.Operand;
        }

        private static void PatchP1(Mono.Cecil.ModuleDefinition m, string depDir)
        {
            var mm = GetType(m, "PCL.ModModpack");
            var mi0 = GetMethod(mm, "ModpackInstall", 0);
            var closure = mm.NestedTypes.First(x => x.Name == "_Closure$__0-0");
            var closureCtor = closure.Methods.First(x => x.Name == ".ctor");
            var closureField = closure.Fields.First(x => x.FieldType.FullName == "System.String");
            var lambda = closure.Methods.First(x => x.Name.StartsWith("_Lambda"));
            var runInThread = GetType(m, "PCL.ModBase").Methods.First(x => x.Name == "RunInThread" && x.Parameters.Count == 1);

            string wpfPath = Path.Combine(depDir, "MeloongCore.Wpf.dll");
            if (!File.Exists(wpfPath)) throw new Exception("P1：MeloongCore.Wpf.dll 未找到");
            var wpfAsm = Mono.Cecil.AssemblyDefinition.ReadAssembly(wpfPath, new Mono.Cecil.ReaderParameters { ReadingMode = Mono.Cecil.ReadingMode.Deferred });
            var dialogs = wpfAsm.MainModule.GetType("MeloongCore.Wpf.Dialogs");
            if (dialogs == null) throw new Exception("P1：Dialogs 类型缺失");
            var selectFile = dialogs.Methods.First(x => x.Name == "SelectFile");
            var selectFileRef = m.ImportReference(selectFile);
            var actionCtor = m.ImportReference(typeof(Action).GetConstructor(new[] { typeof(object), typeof(IntPtr) }));
            var isNullOrEmpty = m.ImportReference(typeof(string).GetMethod("IsNullOrEmpty"));
            var listCount = m.ImportReference(typeof(List<string>).GetProperty("Count").GetGetMethod());
            var listItem = m.ImportReference(typeof(List<string>).GetProperty("Item").GetGetMethod());

            var body = new Mono.Cecil.Cil.MethodBody(mi0);
            body.InitLocals = true;
            var closureLocal = new Mono.Cecil.Cil.VariableDefinition(mi0.Body.Variables[0].VariableType);
            var filesLocal = new Mono.Cecil.Cil.VariableDefinition(m.ImportReference(typeof(List<string>)));
            body.Variables.Add(closureLocal);
            body.Variables.Add(filesLocal);

            var ins = body.Instructions;
            var ret1 = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ret);
            var l1 = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, closureLocal);
            var brFiles = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Brtrue, l1);
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Newobj, closureCtor));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Stloc, closureLocal));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldstr, "选择整合包压缩文件"));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldnull));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldnull));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, selectFileRef));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Stloc, filesLocal));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, filesLocal));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, listCount));
            ins.Add(brFiles);
            ins.Add(ret1);
            ins.Add(l1);
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, filesLocal));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, listItem));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Stfld, closureField));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, closureLocal));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldfld, closureField));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, isNullOrEmpty));
            var l2 = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, closureLocal);
            var brGo = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Brfalse, l2);
            ins.Add(brGo);
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ret));
            ins.Add(l2);
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldftn, lambda));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Newobj, actionCtor));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, runInThread));
            ins.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ret));
            body.MaxStackSize = 8;
            mi0.Body = body;
            wpfAsm.Dispose();
        }

        private static void PatchPageDownloadLeft(Mono.Cecil.ModuleDefinition m)
        {
            // 目标：把「ItemInstall.Checked = true」这句拿掉（2.99.0.x 在 .ctor，2.99.1.1 搬到了 Refresh）
            var t = GetType(m, "PCL.PageDownloadLeft");
            foreach (var md in t.Methods)
            {
                if (!md.HasBody) continue;
                var ins = md.Body.Instructions;
                for (int i = 0; i + 3 < ins.Count; i++)
                {
                    if (ins[i].OpCode != Mono.Cecil.Cil.OpCodes.Ldarg_0) continue;
                    if (!Match(ins[i + 1], Mono.Cecil.Cil.OpCodes.Callvirt, "get_ItemInstall")) continue;
                    if (ins[i + 2].OpCode != Mono.Cecil.Cil.OpCodes.Ldc_I4_1) continue;
                    if (!Match(ins[i + 3], Mono.Cecil.Cil.OpCodes.Callvirt, "Item::set_Checked")) continue;
                    for (int k = 0; k < 4; k++) { ins[i + k].OpCode = Mono.Cecil.Cil.OpCodes.Nop; ins[i + k].Operand = null; }
                    return;
                }
            }
            throw new Exception("下载页入口：结构异常");
        }

        private static void PatchPageSelectRight(Mono.Cecil.ModuleDefinition m)
        {
            int found = 0;
            foreach (var md in GetType(m, "PCL.PageSelectRight").Methods)
            {
                if (!md.HasBody) continue;
                var ins = md.Body.Instructions;
                for (int i = 0; i + 2 < ins.Count; i++)
                {
                    if (Match(ins[i], Mono.Cecil.Cil.OpCodes.Callvirt, "get_BtnEmptyDownload") &&
                        ins[i + 1].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_2 &&
                        Match(ins[i + 2], Mono.Cecil.Cil.OpCodes.Callvirt, "set_Visibility"))
                    {
                        ins[i + 1].OpCode = Mono.Cecil.Cil.OpCodes.Ldc_I4_0;
                        ins[i + 1].Operand = null;
                        found++;
                    }
                }
            }
            if (found < 1) throw new Exception("版本选择页下载按钮：未找到目标");
        }

        private static void PatchPageInstanceModDisabled(Mono.Cecil.ModuleDefinition m)
        {
            var md = GetType(m, "PCL.PageInstanceModDisabled").Methods.First(x => x.Name == "BtnDownload_Loaded");
            var ins = md.Body.Instructions;
            if (ins[0].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_2)
            {
                ins[0].OpCode = Mono.Cecil.Cil.OpCodes.Ldc_I4_0;
                ins[0].Operand = null;
                return;
            }
            // 2.99.1.1：先算「是否启用隐藏页下载」，最后把结果存进 loc.0；把兜底的 Collapsed 改成 Visible
            bool hasGate = false;
            for (int i = 0; i < ins.Count; i++)
                if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Ldstr &&
                    ins[i].Operand != null && (ins[i].Operand.ToString() == "UiHiddenPageDownload")) hasGate = true;
            if (!hasGate) throw new Exception("实例禁用页下载按钮：结构异常");
            for (int i = 0; i + 1 < ins.Count; i++)
            {
                if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_2 &&
                    ins[i + 1].OpCode == Mono.Cecil.Cil.OpCodes.Stloc_0)
                {
                    ins[i].OpCode = Mono.Cecil.Cil.OpCodes.Ldc_I4_0;
                    ins[i].Operand = null;
                    return;
                }
            }
            throw new Exception("实例禁用页下载按钮：结构异常（末尾）");
        }

        private static void PatchPageLaunchLeft(Mono.Cecil.ModuleDefinition m)
        {
            var md = GetType(m, "PCL.PageLaunchLeft").Methods.First(x => x.Name == "RefreshButtonsUI");
            var ins = md.Body.Instructions;
            int found = 0;
            // 2.99.1.1：无实例且未启用「隐藏下载页」时把状态设成 2（隐藏），改成 1（显示“下载游戏”）
            bool hasHiddenGate = false;
            for (int i = 0; i < ins.Count; i++)
                if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Ldstr && ins[i].Operand != null &&
                    (ins[i].Operand.ToString() == "UiHiddenPageDownload")) hasHiddenGate = true;
            if (hasHiddenGate)
            {
                for (int i = 0; i + 1 < ins.Count; i++)
                {
                    if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_2 &&
                        ins[i + 1].OpCode == Mono.Cecil.Cil.OpCodes.Stloc_0)
                    {
                        ins[i].OpCode = Mono.Cecil.Cil.OpCodes.Ldc_I4_1;
                        ins[i].Operand = null;
                        return;
                    }
                }
            }
            for (int i = 0; i + 3 < ins.Count; i++)
            {
                if (Match(ins[i], Mono.Cecil.Cil.OpCodes.Call, "get_McInstanceSelected") &&
                    (ins[i + 1].OpCode == Mono.Cecil.Cil.OpCodes.Brtrue || ins[i + 1].OpCode == Mono.Cecil.Cil.OpCodes.Brtrue_S) &&
                    ins[i + 2].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_1 &&
                    ins[i + 3].OpCode == Mono.Cecil.Cil.OpCodes.Stloc_0)
                {
                    ins[i + 2].OpCode = Mono.Cecil.Cil.OpCodes.Ldc_I4_2;
                    ins[i + 2].Operand = null;
                    found++;
                }
            }
            if (found != 1) throw new Exception("启动页下载游戏：找到 " + found + " 处");
        }

        private static void PatchPageResource(Mono.Cecil.ModuleDefinition m)
        {
            var md = GetType(m, "PCL.PageResource").Methods.First(x => x.Name == "set_PageType");
            var ins = md.Body.Instructions;
            int idx = -1;
            for (int i = 0; i + 6 < ins.Count; i++)
                if (Match(ins[i], Mono.Cecil.Cil.OpCodes.Callvirt, "get_BtnSearchInstallModPack") &&
                    ins[i + 1].OpCode == Mono.Cecil.Cil.OpCodes.Ldarg_1 &&
                    ins[i + 2].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_2 &&
                    ins[i + 3].OpCode == Mono.Cecil.Cil.OpCodes.Pop &&
                    ins[i + 4].OpCode == Mono.Cecil.Cil.OpCodes.Pop &&
                    ins[i + 5].OpCode == Mono.Cecil.Cil.OpCodes.Ldc_I4_2 &&
                    Match(ins[i + 6], Mono.Cecil.Cil.OpCodes.Callvirt, "set_Visibility"))
                { idx = i; break; }
            if (idx < 0)
            {
                // 2.99.1.1：set_PageType 里已经写成「类型 == 整合包 → Visible」，无需补
                for (int i = 0; i + 3 < ins.Count; i++)
                {
                    if (!Match(ins[i], Mono.Cecil.Cil.OpCodes.Callvirt, "get_BtnSearchInstallModPack")) continue;
                    if (ins[i + 1].OpCode != Mono.Cecil.Cil.OpCodes.Ldarg_1) continue;
                    if (ins[i + 2].OpCode != Mono.Cecil.Cil.OpCodes.Ldc_I4_2) continue;
                    return;
                }
                throw new Exception("社区资源安装整合包：结构异常");
            }
            var setVisibility = ins[idx + 6];
            for (int i = idx + 5; i >= idx + 1; i--) ins.RemoveAt(i);
            var vis = Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_0);
            ins.Insert(idx + 1, Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_1));
            ins.Insert(idx + 2, I4(2));
            ins.Insert(idx + 3, Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ceq));
            ins.Insert(idx + 4, Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Brtrue, vis));
            ins.Insert(idx + 5, Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_2));
            ins.Insert(idx + 6, Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Br, setVisibility));
            ins.Insert(idx + 7, vis);
        }

        private static void PatchP7(Mono.Cecil.ModuleDefinition m)
        {
            var ms = GetType(m, "PCL.ModSecret");
            var list = ms.Methods.Where(x => x.Name == "UpdateStart" && x.Parameters.Count >= 1).ToList();
            if (list.Count != 1) throw new Exception("P7：UpdateStart 定位失败（找到 " + list.Count + " 个）");
            var md = list[0];
            if (md.ReturnType.FullName != "System.Void") throw new Exception("P7：签名异常");
            var body = new Mono.Cecil.Cil.MethodBody(md);
            body.Instructions.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ret));
            md.Body = body;
        }

        // ---------------- 第 16 个主题按钮：星空蓝（Id 42） ----------------
        private static void PatchTheme42(Mono.Cecil.ModuleDefinition m)
        {
            var pageSetup = GetType(m, "PCL.PageSetupUI");
            var ctor = pageSetup.Methods.First(x => x.Name == ".ctor" && x.Parameters.Count == 0);
            var body = ctor.Body;
            var ins = body.Instructions;

            // 幂等：已注入过则跳过
            foreach (var x in ins)
                if (x.OpCode == Mono.Cecil.Cil.OpCodes.Ldstr && (string)x.Operand == "星空蓝") return;

            int initIdx = -1;
            for (int i = 0; i < ins.Count; i++)
                if (ins[i].OpCode == Mono.Cecil.Cil.OpCodes.Call && ins[i].Operand != null &&
                    ins[i].Operand.ToString().Contains("PageSetupUI::InitializeComponent")) { initIdx = i; break; }
            if (initIdx < 0) throw new Exception("主题 42：InitializeComponent 未找到");

            var radioType = GetType(m, "PCL.MyRadioBox");
            var radioCtor = radioType.Methods.First(x => x.Name == ".ctor" && x.Parameters.Count == 0);
            var setText = radioType.Methods.First(x => x.Name == "set_Text");
            var ss = GetType(m, "PCL.SettingService");
            var setKey = ss.Methods.First(x => x.Name == "SetKey");
            var setValue = ss.Methods.First(x => x.Name == "SetValue");
            var getPan = pageSetup.Methods.First(x => x.Name == "get_PanLauncherTheme");
            var getRadio14 = pageSetup.Methods.First(x => x.Name == "get_RadioLauncherTheme14");

            Assembly pf = Assembly.Load("PresentationFramework, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
            Assembly pc = Assembly.Load("PresentationCore, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
            Type feT = pf.GetType("System.Windows.FrameworkElement");
            Type gridT = pf.GetType("System.Windows.Controls.Grid");
            Type panelT = pf.GetType("System.Windows.Controls.Panel");
            Type uicT = pf.GetType("System.Windows.Controls.UIElementCollection");
            Type rdT = pf.GetType("System.Windows.Controls.RowDefinition");
            Type rdcT = pf.GetType("System.Windows.Controls.RowDefinitionCollection");
            Type glT = pf.GetType("System.Windows.GridLength");
            Type gutT = pf.GetType("System.Windows.GridUnitType");
            Type uiT = pc.GetType("System.Windows.UIElement");

            var setToolTip = m.ImportReference(feT.GetProperty("ToolTip").GetSetMethod());
            var setHeight = m.ImportReference(feT.GetProperty("Height").GetSetMethod());
            var setColumn = m.ImportReference(gridT.GetMethod("SetColumn", new[] { uiT, typeof(int) }));
            var setRow = m.ImportReference(gridT.GetMethod("SetRow", new[] { uiT, typeof(int) }));
            var getRows = m.ImportReference(gridT.GetProperty("RowDefinitions").GetGetMethod());
            var getChildren = m.ImportReference(panelT.GetProperty("Children").GetGetMethod());
            var addChild = m.ImportReference(uicT.GetMethod("Add", new[] { uiT }));
            var rdCtor = m.ImportReference(rdT.GetConstructor(Type.EmptyTypes));
            var rdSetHeight = m.ImportReference(rdT.GetProperty("Height").GetSetMethod());
            var rdAdd = m.ImportReference(rdcT.GetMethod("Add", new[] { rdT }));
            var glCtor = m.ImportReference(glT.GetConstructor(new[] { typeof(double), gutT }));

            var rb = new Mono.Cecil.Cil.VariableDefinition(radioType);
            body.Variables.Add(rb);
            body.InitLocals = true;

            var code = new List<Mono.Cecil.Cil.Instruction>();
            // var rb = new MyRadioBox();
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Newobj, radioCtor));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Stloc, rb));
            // rb.Text = "星空蓝";
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, rb));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldstr, "星空蓝"));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, setText));
            // rb.ToolTip = "...";
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, rb));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldstr, "生命、宇宙以及一切的终极答案..."));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, setToolTip));
            // Grid.SetColumn(rb, 5); Grid.SetRow(rb, 2);  // 第三行最后一个
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, rb));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_5));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, setColumn));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, rb));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_2));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, setRow));
            // SettingService.SetKey(rb, "UiLauncherTheme"); SettingService.SetValue(rb, "42");
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, rb));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldstr, "UiLauncherTheme"));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, setKey));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, rb));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldstr, "42"));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, setValue));
            // this.PanLauncherTheme.Height = 120;
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, getPan));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_R8, 120.0));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, setHeight));
            // this.PanLauncherTheme.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, getPan));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, getRows));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Newobj, rdCtor));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Dup));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_R8, 1.0));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_2));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Newobj, glCtor));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, rdSetHeight));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, rdAdd));
            // this.PanLauncherTheme.Children.Add(rb);
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, getPan));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, getChildren));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldloc, rb));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, addChild));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Pop));
            // Grid.SetRow(this.RadioLauncherTheme14, 3); Grid.SetColumn(this.RadioLauncherTheme14, 2);
            // 把「自定义」从第 3 行第 6 列移到第 4 行第 2 列，使星空蓝排在它前面
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, getRadio14));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_3));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, setRow));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldarg_0));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Callvirt, getRadio14));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ldc_I4_1));
            code.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Call, setColumn));

            body.MaxStackSize = 8;
            int at = initIdx + 1;
            foreach (var x in code) ins.Insert(at++, x);
        }

        private static void Verify(Mono.Cecil.ModuleDefinition m)
        {
            int bad = 0;
            foreach (var t in AllTypes(m))
            {
                foreach (var md in t.Methods)
                {
                    if (!md.HasBody) continue;
                    var set = new HashSet<Mono.Cecil.Cil.Instruction>(md.Body.Instructions);
                    foreach (var x in md.Body.Instructions)
                    {
                        var target = x.Operand as Mono.Cecil.Cil.Instruction;
                        if (target != null && !set.Contains(target)) bad++;
                        var arr = x.Operand as Mono.Cecil.Cil.Instruction[];
                        if (arr != null) foreach (var z in arr) if (!set.Contains(z)) bad++;
                    }
                    foreach (var eh in md.Body.ExceptionHandlers)
                        foreach (var pin in new[] { eh.TryStart, eh.TryEnd, eh.HandlerStart, eh.HandlerEnd, eh.FilterStart })
                            if (pin != null && !set.Contains(pin)) bad++;
                }
            }
            if (bad > 0) throw new Exception("写盘前校验失败：" + bad + " 处悬空引用");
        }

        private static void VerifyFileStructure(string path, bool checkPacks = false)
        {
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(path);
            try
            {
                Verify(asm.MainModule);
                if (checkPacks && (!PackDispatchReady(asm.MainModule) || !PackListReady(asm.MainModule)))
                    throw new Exception("整合包安装调度或详情页校验失败，未写入补丁。");
            }
            finally { asm.Dispose(); }
        }

        private static void VerifyFile(string path)
        {
            var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(path);
            var m = asm.MainModule;
            var list = GetStatusFromModule(m);
            if (list.Any(x => !x.Applied)) throw new Exception("写盘后复检失败：" + string.Join("、", list.Where(x => !x.Applied).Select(x => x.Name).ToArray()));
            asm.Dispose();
        }

        private static List<PatchInfo> GetStatusFromModule(Mono.Cecil.ModuleDefinition m)
        {
            // 复用 GetStatus 的判定逻辑需要文件路径，这里简化：只检查关键标记
            var list = new List<PatchInfo>();
            var pdi = m.GetType("PCL.PageDownloadInstall");
            bool p3 = false;
            if (pdi != null)
            {
                var mi = pdi.Methods.FirstOrDefault(x => x.Name == "LoaderInit");
                if (mi != null && mi.HasBody)
                    foreach (var ins in mi.Body.Instructions)
                        if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Ldsfld && ins.Operand.ToString().Contains("DlClientListLoader")) { p3 = true; break; }
            }
            list.Add(new PatchInfo("下载页加载器", "", p3));
            var mm = m.GetType("PCL.ModModpack");
            bool p2 = false, p1 = false;
            if (mm != null)
            {
                p2 = PackDispatchReady(m);
                var mi0 = mm.Methods.FirstOrDefault(x => x.Name == "ModpackInstall" && x.Parameters.Count == 0);
                if (mi0 != null && mi0.HasBody)
                    foreach (var ins in mi0.Body.Instructions)
                        if (ins.OpCode == Mono.Cecil.Cil.OpCodes.Call && ins.Operand.ToString().Contains("Dialogs::SelectFile")) { p1 = true; break; }
            }
            list.Add(new PatchInfo("整合包安装调度", "", p2));
            list.Add(new PatchInfo("本地整合包安装", "", p1));
            var prd = m.GetType("PCL.PageDownloadResourceDetail");
            bool p6 = false;
            if (prd != null)
            {
                p6 = PackListReady(m);
            }
            list.Add(new PatchInfo("资源详情页一键安装", "", p6));
            var ms = m.GetType("PCL.ModSecret");
            bool p7 = false;
            if (ms != null)
            {
                var mi = ms.Methods.FirstOrDefault(x => x.Name == "UpdateStart" && x.Parameters.Count >= 1);
                p7 = mi != null && mi.HasBody && mi.Body.Instructions.Count == 1;
            }
            list.Add(new PatchInfo("禁用自更新", "", p7));
            return list;
        }

        private static IEnumerable<TypeDefinition> AllTypes(Mono.Cecil.ModuleDefinition m)
        {
            foreach (var t in m.Types)
            {
                yield return t;
                foreach (var n in Nested(t)) yield return n;
            }
        }

        private static IEnumerable<TypeDefinition> Nested(TypeDefinition t)
        {
            foreach (var n in t.NestedTypes)
            {
                yield return n;
                foreach (var x in Nested(n)) yield return x;
            }
        }
    }

    // ======================================================================
    //  命令行
    // ======================================================================
    // ======================================================================
    //  检查更新：读取官网上的 version.json
    //
    //  version.json（https://pt.laijalen.cn/version.json）格式：
    //  {
    //    "version": "2.1.0.0",
    //    "date": "2026-11-05",
    //    "download": "https://pt.laijalen.cn/download/PCL%20Tools.exe",
    //    "notes": ["修复 xxx", "新增 yyy"]
    //  }
    // ======================================================================
    internal class UpdateInfo
    {
        public string Latest = "";
        public string Date = "";
        public string Url = "";
        public string Notes = "";
        public string Raw = "";
        public string Error = "";
        public bool Ok { get { return Error.Length == 0; } }
    }

    internal static class UpdateKit
    {
        public const string Site = "https://pt.laijalen.cn/";
        public const string Manifest = Site + "version.json";
        public const string DownloadUrl = Site + "download/PCL%20Tools.exe";

        public static string CurrentVersion
        {
            get
            {
                try { return Assembly.GetExecutingAssembly().GetName().Version.ToString(); }
                catch { return "0.0.0.0"; }
            }
        }

        public static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { throw new InvalidOperationException("无法打开浏览器：" + ex.Message, ex); }
        }

        public static UpdateInfo Check()
        {
            var info = new UpdateInfo();
            try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls; }
            catch { }
            try
            {
                using (var wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    wc.Headers[HttpRequestHeader.UserAgent] = "PCL Tools/" + CurrentVersion;
                    wc.Headers[HttpRequestHeader.CacheControl] = "no-cache";
                    info.Raw = wc.DownloadString(Manifest);
                }
                info.Latest = JsonValue(info.Raw, "version");
                info.Date = JsonValue(info.Raw, "date");
                info.Url = JsonValue(info.Raw, "download");
                info.Notes = JsonArray(info.Raw, "notes");
                if (info.Url.Length == 0) info.Url = DownloadUrl;
                if (info.Latest.Length == 0) info.Error = "version.json 里没有 version 字段";
            }
            catch (Exception ex)
            {
                info.Error = ex.Message;
            }
            return info;
        }

        public static int CompareVersion(string a, string b)
        {
            int[] x = ParseParts(a);
            int[] y = ParseParts(b);
            for (int i = 0; i < 4; i++)
                if (x[i] != y[i]) return x[i] < y[i] ? -1 : 1;
            return 0;
        }

        public static bool IsNewer(string remote, string local)
        {
            return CompareVersion(remote, local) > 0;
        }

        private static int[] ParseParts(string v)
        {
            var r = new int[4];
            if (string.IsNullOrEmpty(v)) return r;
            string[] p = v.Trim().Split('.');
            for (int i = 0; i < 4 && i < p.Length; i++)
            {
                int n = 0;
                int.TryParse(p[i].Trim(), out n);
                r[i] = n;
            }
            return r;
        }

        private static string JsonValue(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return "";
            int k = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (k < 0) return "";
            int colon = json.IndexOf(':', k);
            if (colon < 0) return "";
            int i = colon + 1;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            if (i >= json.Length) return "";
            if (json[i] == '"')
            {
                var sb = new StringBuilder();
                for (int j = i + 1; j < json.Length; j++)
                {
                    char c = json[j];
                    if (c == '\\' && j + 1 < json.Length)
                    {
                        char n = json[j + 1];
                        if (n == 'n') sb.Append('\n');
                        else if (n == 'r') sb.Append('\r');
                        else if (n == 't') sb.Append('\t');
                        else sb.Append(n);
                        j++;
                    }
                    else if (c == '"') break;
                    else sb.Append(c);
                }
                return sb.ToString();
            }
            int e = i;
            while (e < json.Length && json[e] != ',' && json[e] != '}' && json[e] != ']' && json[e] != '\n') e++;
            return json.Substring(i, e - i).Trim();
        }

        private static string JsonArray(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return "";
            int k = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (k < 0) return "";
            int lb = json.IndexOf('[', k);
            if (lb < 0) return "";
            int rb = json.IndexOf(']', lb);
            if (rb < 0) return "";
            string body = json.Substring(lb + 1, rb - lb - 1);
            var parts = new List<string>();
            int i = 0;
            while (i < body.Length)
            {
                int q = body.IndexOf('"', i);
                if (q < 0) break;
                var sb = new StringBuilder();
                int e = q + 1;
                while (e < body.Length && body[e] != '"')
                {
                    if (body[e] == '\\' && e + 1 < body.Length) { sb.Append(body[e + 1]); e += 2; continue; }
                    sb.Append(body[e]);
                    e++;
                }
                parts.Add(sb.ToString());
                i = e + 1;
            }
            return string.Join(" · ", parts.ToArray());
        }
    }

    // ======================================================================
    //  PclBridge：PCL 正在运行时，用 UI 自动化让它立刻应用设置
    // ======================================================================
    internal static class Cli
    {
        public static string Execute(string[] args)
        {
            var sb = new StringBuilder();
            KeyData k = Core.LoadOrCreateKey();
            string detail;
            string id = Core.DetectIdentify(out detail);
            string cmd = args[0];
            if (cmd == "--update")
            {
                sb.AppendLine("current  = " + UpdateKit.CurrentVersion);
                UpdateInfo ui = UpdateKit.Check();
                if (!ui.Ok)
                {
                    sb.AppendLine("error    = " + ui.Error);
                    return sb.ToString();
                }
                sb.AppendLine("latest   = " + ui.Latest + "（" + ui.Date + "）");
                sb.AppendLine("newer    = " + (UpdateKit.IsNewer(ui.Latest, UpdateKit.CurrentVersion) ? "yes" : "no"));
                sb.AppendLine("download = " + ui.Url);
                if (ui.Notes.Length > 0) sb.AppendLine("notes    = " + ui.Notes);
                return sb.ToString();
            }
            if (cmd == "--state")
            {
                sb.AppendLine("identify = " + id);
                sb.AppendLine("detail   = " + detail);
                sb.AppendLine("pub      = " + k.PubB64);
                sb.AppendLine("hide2    = " + Core.ReadEncrypted("UiLauncherThemeHide2", id, "<none>"));
                sb.AppendLine("hide     = " + Core.ReadEncrypted("UiLauncherThemeHide", id, "<none>"));
                sb.AppendLine("potatoes = " + Core.ReadEncrypted("Potatoes", id, "<none>"));
                string exe = Core.FindPclExe();
                sb.AppendLine("pcl      = " + exe);
                if (exe != null)
                {
                    sb.AppendLine("version  = " + Patcher.VersionOf(exe));
                    sb.AppendLine("installed= " + (Core.PublicKeyInstalled(exe, k.PubB64) ? "本机公钥" : "官方公钥"));
                    sb.AppendLine("theme    = " + (Core.ReadThemeInIni(exe) ?? "<none>"));
                    foreach (PatchInfo p in Patcher.GetStatus(exe))
                        sb.AppendLine("patch    = " + (p.Applied ? "[x] " : "[ ] ") + p.Name);
                }
                return sb.ToString();
            }
            if (cmd == "--gen")
            {
                string feats = args.Length > 1 ? args[1] : "Rank23,Update,Theme9";
                string code = Core.BuildCode(id, feats, k);
                CodeResult r = Core.ParseCode(code, id, k);
                sb.AppendLine("features = " + feats);
                sb.AppendLine("code     = " + code);
                sb.AppendLine("selftest = " + (r.Ok ? "签名有效" : r.Error));
                return sb.ToString();
            }
            if (cmd == "--check")
            {
                CodeResult r = Core.ParseCode(args.Length > 1 ? args[1] : "", id, k);
                sb.AppendLine("ok       = " + r.Ok);
                sb.AppendLine("official = " + r.Official);
                sb.AppendLine("mine     = " + r.Mine);
                sb.AppendLine("payload  = " + r.Payload);
                sb.AppendLine("features = " + r.Features);
                sb.AppendLine("error    = " + r.Error);
                return sb.ToString();
            }
            if (cmd == "--unlock")
            {
                int theme = args.Length > 1 ? int.Parse(args[1]) : 9;
                if (theme == 8 || theme == 14)
                    return "主题 " + theme + " 的解锁判定不走 UiLauncherThemeHide2（秋仪金看 Rank 等级、自定义看已解锁隐藏主题数量），无法用此命令解锁。";
                bool changed;
                string list = Core.UnlockTheme(theme, id, out changed);
                sb.AppendLine("theme    = " + theme);
                sb.AppendLine("changed  = " + changed);
                sb.AppendLine("hide2    = " + list);
                string exe = Core.FindPclExe();
                if (exe != null)
                {
                    Core.SetThemeInIni(exe, theme);
                    sb.AppendLine("setup.ini= " + Core.SetupIniPath(exe) + " -> UiLauncherTheme:" + theme);
                }
                return sb.ToString();
            }
            if (cmd == "--lock")
            {
                int theme = args.Length > 1 ? int.Parse(args[1]) : 0;
                if (!Core.IsLockableTheme(theme))
                    return "主题 " + theme + " 不支持锁定（只支持普通隐藏主题 5/6/7/9/10/11/12/13：秋仪金 8 看 Rank、自定义 14 看已解锁数量、星空蓝 42 恒解锁、0–4 是默认主题）。";
                bool ch;
                string list = Core.LockTheme(theme, id, out ch);
                sb.AppendLine("theme    = " + theme);
                sb.AppendLine("changed  = " + ch);
                sb.AppendLine("hide2    = " + list);
                return sb.ToString();
            }
            if (cmd == "--lock-all")
            {
                List<int> removed = Core.LockAllHiddenThemes(id);
                sb.AppendLine("removed  = " + (removed.Count == 0 ? "<none>" : string.Join(",", removed.ConvertAll(x => x.ToString()).ToArray())));
                sb.AppendLine("hide2    = " + Core.ReadEncrypted("UiLauncherThemeHide2", id, "<none>"));
                return sb.ToString();
            }

            if (cmd == "--theme")
            {
                int theme = args.Length > 1 ? int.Parse(args[1]) : 42;
                string exe = Core.FindPclExe();
                if (exe == null) return "未找到 PCL 主程序";
                ThemeItem t = ThemeKit.Find(theme);
                if (t == null) return "未知主题：" + theme;
                sb.Append(ThemeKit.Apply(exe, id, theme, t.Hidden));
                return sb.ToString();
            }
            if (cmd == "--themes")
            {
                List<string> unlocked = Core.GetUnlockedThemes(id);
                foreach (ThemeItem t in ThemeKit.All)
                {
                    bool avail = t.Id == 42 || !t.Hidden || unlocked.Contains(t.Id.ToString());
                    sb.AppendLine((avail ? "[x] " : "[ ] ") + t.Id.ToString().PadLeft(2) + "  " + t.Name + "    " + t.Desc);
                }
                return sb.ToString();
            }
            if (cmd == "--patch-download")
            {
                string exe = Core.FindPclExe();
                if (exe == null) return "未找到 PCL 主程序";
                var lines = new StringBuilder();
                string r = Patcher.Apply(exe, delegate(string s) { lines.AppendLine("  " + s); });
                return lines.ToString() + r;
            }
            if (cmd == "--unpatch-download")
            {
                string exe = Core.FindPclExe();
                if (exe == null) return "未找到 PCL 主程序";
                var lines = new StringBuilder();
                return Patcher.Restore(exe, delegate(string s) { lines.AppendLine("  " + s); });
            }
            if (cmd == "--patch-theme42")
            {
                string exe = Core.FindPclExe();
                if (exe == null) return "未找到 PCL 主程序";
                var lines = new StringBuilder();
                string r = Patcher.ApplyThemeButton(exe, delegate(string s) { lines.AppendLine("  " + s); });
                return lines.ToString() + r;
            }
            if (cmd == "--restore-update")
            {
                string exe = Core.FindPclExe();
                if (exe == null) return "未找到 PCL 主程序";
                var lines = new StringBuilder();
                return Patcher.RestoreUpdate(exe, delegate(string s) { lines.AppendLine("  " + s); });
            }
            if (cmd == "--hide-theme42")
            {
                string exe = Core.FindPclExe();
                if (exe == null) return "未找到 PCL 主程序";
                var lines = new StringBuilder();
                return Patcher.HideTheme42(exe, delegate(string s) { lines.AppendLine("  " + s); });
            }
            if (cmd == "--patch-status")
            {
                string exe = Core.FindPclExe();
                if (exe == null) return "未找到 PCL 主程序";
                sb.AppendLine("pcl      = " + exe);
                sb.AppendLine("version  = " + Patcher.VersionOf(exe));
                foreach (PatchInfo p in Patcher.GetStatus(exe))
                    sb.AppendLine((p.Applied ? "[x] " : "[ ] ") + p.Name + "    " + p.Detail);
                return sb.ToString();
            }
            if (cmd == "--install")
            {
                string exe = Core.FindPclExe();
                if (exe == null) return "未找到 PCL 主程序";
                sb.AppendLine(Core.InstallPublicKey(exe, k.PubB64));
                string cur = Core.ReadEncrypted("Potatoes", id, "");
                var feats = new List<string>();
                foreach (string c in Core.SplitList(cur))
                {
                    CodeResult pr = Core.ParseCode(c, id, k);
                    if (pr.Ok)
                        foreach (string f in pr.Payload.Split(','))
                            if (f.Trim().Length > 0) feats.Add(f.Trim());
                }
                var uniq = feats.Distinct().ToList();
                if (!uniq.Contains("Theme9")) uniq.Add("Theme9");
                string newCode = Core.BuildCode(id, string.Join(",", uniq.ToArray()), k);
                Core.WriteEncrypted("Potatoes", newCode, id);
                sb.AppendLine("migrated = " + string.Join(",", uniq.ToArray()));
                sb.AppendLine("code     = " + newCode);
                return sb.ToString();
            }
            if (cmd == "--restore")
            {
                string exe = Core.FindPclExe();
                if (exe == null) return "未找到 PCL 主程序";
                return Core.RestoreOfficialKey(exe);
            }
            if (cmd == "--setpotato")
            {
                Core.WriteEncrypted("Potatoes", args.Length > 1 ? args[1] : "", id);
                return "potatoes 已写回：" + (args.Length > 1 ? args[1] : "");
            }
            if (cmd == "--selftest")
            {
                SelfTest.Run();
                return "selftest done";
            }
            return "未知命令：" + cmd;
        }
    }

    // ======================================================================
    //  自检
    // ======================================================================
    internal static class SelfTest
    {
        public static void Run()
        {
            string detail;
            string id = Core.DetectIdentify(out detail);
            Console.WriteLine("identify = " + id);
            Console.WriteLine("detail   = " + detail);
            KeyData k = Core.LoadOrCreateKey();
            Console.WriteLine("pub      = " + k.PubB64 + "  (len " + k.PubB64.Length + ")");
            string code = Core.BuildCode(id, "Rank23,Update,Theme9", k);
            Console.WriteLine("code     = " + code);
            CodeResult r = Core.ParseCode(code, id, k);
            Console.WriteLine("parse    = ok=" + r.Ok + " mine=" + r.Mine + " official=" + r.Official + " feats=" + r.Features + " err=" + r.Error);
            string sample = "CD11LWV%v9CE3fYwWfe1QJ3QX44ISPmaA0HXnlvN3E2j5GffYuqqnr72dYBBiMOal/Gtbx9%LlOIR7fTeXtTiogRhApp#UmFuazIzLFVwZGF0ZSxUaGVtZTgp";
            CodeResult s = Core.ParseCode(sample, id, k);
            Console.WriteLine("sample   = ok=" + s.Ok + " official=" + s.Official + " feats=" + s.Features + " err=" + s.Error);
            string plain = "Rank23,Update,Theme9";
            string enc = Core.DesEncrypt(plain, id);
            Console.WriteLine("des      = " + enc + " -> " + Core.DesDecrypt(enc, id));
            Console.WriteLine("hide2    = " + Core.ReadEncrypted("UiLauncherThemeHide2", id, "<none>"));
            Console.WriteLine("potatoes = " + Core.ReadEncrypted("Potatoes", id, "<none>"));
            string pcl = Core.FindPclExe();
            Console.WriteLine("pcl      = " + pcl);
            if (pcl != null)
            {
                Console.WriteLine("version  = " + Patcher.VersionOf(pcl));
                Console.WriteLine("theme    = " + (Core.ReadThemeInIni(pcl) ?? "<none>"));
                foreach (PatchInfo p in Patcher.GetStatus(pcl))
                    Console.WriteLine("patch    = " + (p.Applied ? "[x] " : "[ ] ") + p.Name);
            }
        }
    }

    // ======================================================================
    //  程序入口
    // ======================================================================
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // 先让 Patcher 的静态构造函数跑一遍：它会给 AppDomain 挂上内嵌 Mono.Cecil 的解析器。
            // 少了这一步，CLI 或界面上第一次碰 Cecil 时会直接 FileNotFound（JIT 阶段就抛，try/catch 拦不住）。
            try { System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Patcher).TypeHandle); }
            catch { }

            if (args.Length > 0 && args[0].StartsWith("--"))
            {
                string res;
                try { res = Cli.Execute(args); }
                catch (Exception ex)
                {
                    res = "错误：" + ex.GetType().FullName;
                    try { res += "\r\n" + ex.Message; } catch { }
                    try { res += "\r\n" + ex.StackTrace; } catch { }
                }
                try { File.WriteAllText(Path.Combine(Core.BaseDir, "cli_last.txt"), res, new UTF8Encoding(false)); } catch { }
                return;
            }
            try
            {
                var app = new Application();
                app.Run(new MainWindow());
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(Path.Combine(Core.BaseDir, "wpf_error.txt"), ex.ToString()); } catch { }
            }
        }
    }
}
