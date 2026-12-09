using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Kraplia
{
    /// Передача з телефона через домашній Wi‑Fi: Крапля відкриває маленьку сторінку,
    /// телефон заходить на неї за QR-кодом і надсилає фото, файли чи текст.
    /// Адреса містить випадковий ключ, тож без QR-коду сторінку не відкрити. Вимикається сама через 20 хвилин тиші.
    class PhoneLink
    {
        TcpListener listener;
        string token;
        DateTime lastUse;
        Timer idle;
        public volatile bool Running;
        public int Clients;
        public string Url;
        public Action<string> FileReceived;
        public Action<string> TextReceived;
        public Func<string[]> ShelfFiles;

        static string inboxOverride;   // для перевірок

        public static string InboxDir
        {
            get
            {
                string d = inboxOverride ?? Path.Combine(Island.DownloadsDir, "Kraplia");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        /// Запускає сервер; повертає текст помилки або null.
        public string Start()
        {
            if (Running) return null;
            string ip = LocalIp();
            if (ip == null) return L.T("Комп'ютер не підключений до мережі Wi‑Fi чи кабелем");
            var bytes = new byte[9];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(bytes);
            token = Convert.ToBase64String(bytes).Replace('+', 'x').Replace('/', 'y').Replace("=", "");
            Exception last = null;
            for (int port = 8765; port < 8785; port++)
            {
                try
                {
                    listener = new TcpListener(IPAddress.Any, port);
                    listener.Start();
                    Url = "http://" + ip + ":" + port + "/" + token;
                    break;
                }
                catch (Exception e) { last = e; listener = null; }
            }
            if (listener == null) return last != null ? last.Message : "port";
            Running = true;
            Clients = 0;
            lastUse = DateTime.Now;
            var t = new Thread(AcceptLoop) { IsBackground = true };
            t.Start();
            idle = new Timer(_ => { if (Running && (DateTime.Now - lastUse).TotalMinutes > 20) Stop(); }, null, 60000, 60000);
            Log.Write("phone link on " + ip);
            return null;
        }

        public void Stop()
        {
            Running = false;
            try { if (listener != null) listener.Stop(); } catch { }
            listener = null;
            if (idle != null) { idle.Dispose(); idle = null; }
        }

        static string LocalIp()
        {
            string best = null;
            int bestScore = -1;
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    var props = ni.GetIPProperties();
                    bool gw = false;
                    foreach (var g in props.GatewayAddresses) if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) gw = true;
                    string desc = (ni.Description + " " + ni.Name).ToLowerInvariant();
                    bool virt = desc.Contains("virtual") || desc.Contains("vmware") || desc.Contains("hyper-v") || desc.Contains("vpn") || desc.Contains("wsl") || desc.Contains("tap");
                    foreach (var a in props.UnicastAddresses)
                    {
                        if (a.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string s = a.Address.ToString();
                        if (s.StartsWith("169.254.") || s.StartsWith("127.")) continue;
                        bool priv = s.StartsWith("192.168.") || s.StartsWith("10.") || (s.StartsWith("172.") && IsPriv172(s));
                        int score = (gw ? 4 : 0) + (priv ? 2 : 0) + (virt ? 0 : 1) + (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 1 : 0);
                        if (score > bestScore) { bestScore = score; best = s; }
                    }
                }
            }
            catch { }
            return best;
        }

        static bool IsPriv172(string s)
        {
            var p = s.Split('.');
            int b;
            return p.Length > 1 && int.TryParse(p[1], out b) && b >= 16 && b <= 31;
        }

        void AcceptLoop()
        {
            while (Running)
            {
                TcpClient c;
                try { c = listener.AcceptTcpClient(); }
                catch { break; }
                var t = new Thread(() => Serve(c)) { IsBackground = true };
                t.Start();
            }
        }

        void Serve(TcpClient c)
        {
            try
            {
                using (c)
                using (var s = c.GetStream())
                {
                    c.ReceiveTimeout = 30000;
                    c.SendTimeout = 30000;
                    string head = ReadHead(s);
                    if (head == null) return;
                    var lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None);
                    var first = lines[0].Split(' ');
                    if (first.Length < 2) return;
                    string method = first[0], path = Uri.UnescapeDataString(first[1].Split('?')[0]);
                    var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 1; i < lines.Length; i++)
                    {
                        int k = lines[i].IndexOf(':');
                        if (k > 0) headers[lines[i].Substring(0, k).Trim()] = lines[i].Substring(k + 1).Trim();
                    }
                    string pre = "/" + token;
                    if (!path.StartsWith(pre)) { Send(s, 404, "text/plain", Encoding.UTF8.GetBytes("Not found")); return; }
                    lastUse = DateTime.Now;
                    string rest = path.Substring(pre.Length);
                    if (method == "GET" && (rest == "" || rest == "/"))
                    {
                        Interlocked.Increment(ref Clients);
                        bool ok = first[1].Contains("ok=");
                        Send(s, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Page(ok)));
                    }
                    else if (method == "GET" && rest.StartsWith("/f/"))
                    {
                        int idx;
                        var files = ShelfFiles != null ? ShelfFiles() : new string[0];
                        if (!int.TryParse(rest.Substring(3), out idx) || idx < 0 || idx >= files.Length || !File.Exists(files[idx])) { Send(s, 404, "text/plain", Encoding.UTF8.GetBytes("Not found")); return; }
                        SendFile(s, files[idx]);
                    }
                    else if (method == "POST" && rest == "/up")
                    {
                        string len;
                        long n;
                        if (!headers.TryGetValue("Content-Length", out len) || !long.TryParse(len, out n) || n < 0 || n > 1L << 30) { Send(s, 413, "text/plain", Encoding.UTF8.GetBytes("Too large")); return; }
                        string ct;
                        headers.TryGetValue("Content-Type", out ct);
                        int bi = ct == null ? -1 : ct.IndexOf("boundary=");
                        if (bi < 0) { Send(s, 400, "text/plain", Encoding.UTF8.GetBytes("Bad request")); return; }
                        string boundary = ct.Substring(bi + 9).Trim('"');
                        string tmp = Path.Combine(Path.GetTempPath(), "kraplia-up-" + Guid.NewGuid().ToString("N"));
                        try
                        {
                            using (var f = File.Create(tmp)) Copy(s, f, n);
                            int got = Multipart(tmp, boundary);
                            var red = Encoding.ASCII.GetBytes("HTTP/1.1 303 See Other\r\nLocation: " + pre + "?ok=" + got + "\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                            s.Write(red, 0, red.Length);
                        }
                        finally { try { File.Delete(tmp); } catch { } }
                    }
                    else Send(s, 404, "text/plain", Encoding.UTF8.GetBytes("Not found"));
                }
            }
            catch (Exception e) { Log.Write("phone: " + e.Message); }
        }

        static string ReadHead(Stream s)
        {
            var buf = new List<byte>();
            int b;
            while ((b = s.ReadByte()) >= 0)
            {
                buf.Add((byte)b);
                int n = buf.Count;
                if (n >= 4 && buf[n - 4] == 13 && buf[n - 3] == 10 && buf[n - 2] == 13 && buf[n - 1] == 10) return Encoding.UTF8.GetString(buf.ToArray(), 0, n - 4);
                if (n > 32768) return null;
            }
            return null;
        }

        static void Copy(Stream from, Stream to, long n)
        {
            var b = new byte[81920];
            while (n > 0)
            {
                int r = from.Read(b, 0, (int)Math.Min(b.Length, n));
                if (r <= 0) break;
                to.Write(b, 0, r);
                n -= r;
            }
        }

        static void Send(Stream s, int code, string type, byte[] body)
        {
            string status = code == 200 ? "OK" : code == 404 ? "Not Found" : code == 413 ? "Payload Too Large" : "Bad Request";
            var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + " " + status + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length +
                                            "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
            s.Write(h, 0, h.Length);
            s.Write(body, 0, body.Length);
        }

        static void SendFile(Stream s, string path)
        {
            using (var f = File.OpenRead(path))
            {
                string name = Path.GetFileName(path);
                string ascii = Encoding.ASCII.GetString(Encoding.ASCII.GetBytes(name)).Replace('?', '_').Replace('"', '_');
                var h = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: " + f.Length +
                    "\r\nContent-Disposition: attachment; filename=\"" + ascii + "\"; filename*=UTF-8''" + Uri.EscapeDataString(name) + "\r\nConnection: close\r\n\r\n");
                s.Write(h, 0, h.Length);
                Copy(f, s, f.Length);
            }
        }

        /// Розбирає multipart/form-data з тимчасового файлу; повертає кількість отриманих файлів і текстів.
        int Multipart(string tmp, string boundary)
        {
            int got = 0;
            byte[] delim = Encoding.ASCII.GetBytes("\r\n--" + boundary);
            using (var f = File.OpenRead(tmp))
            {
                // перед першою частиною немає \r\n — додаємо його подумки
                long pos = IndexOf(f, Encoding.ASCII.GetBytes("--" + boundary), 0);
                if (pos < 0) return 0;
                pos += boundary.Length + 2;
                while (true)
                {
                    f.Position = pos;
                    if (f.ReadByte() == '-' ) break;           // кінцеве «--»
                    f.Position = pos + 2;                         // \r\n
                    string ph = ReadHead(f);
                    if (ph == null) break;
                    long start = f.Position;
                    long end = IndexOf(f, delim, start);
                    if (end < 0) break;
                    string name = Attr(ph, "name"), file = Attr(ph, "filename");
                    if (!string.IsNullOrEmpty(file) && end > start)
                    {
                        string safe = SafeName(Path.GetFileName(file.Replace('/', '\\')));
                        string dst = Unique(Path.Combine(InboxDir, safe));
                        using (var o = File.Create(dst)) { f.Position = start; Copy(f, o, end - start); }
                        got++;
                        if (FileReceived != null) FileReceived(dst);
                    }
                    else if (name == "text" && end > start && end - start < 1 << 20)
                    {
                        var b = new byte[end - start];
                        f.Position = start;
                        f.Read(b, 0, b.Length);
                        string t = Encoding.UTF8.GetString(b).Trim();
                        if (t.Length > 0) { got++; if (TextReceived != null) TextReceived(t); }
                    }
                    pos = end + delim.Length;
                }
            }
            return got;
        }

        static long IndexOf(Stream f, byte[] pat, long from)
        {
            f.Position = from;
            var buf = new byte[1 << 16];
            long baseOff = from;
            int keep = 0;
            while (true)
            {
                int r = f.Read(buf, keep, buf.Length - keep);
                int len = keep + r;
                if (len < pat.Length) return -1;
                for (int i = 0; i <= len - pat.Length; i++)
                {
                    if (buf[i] != pat[0]) continue;
                    int j = 1;
                    while (j < pat.Length && buf[i + j] == pat[j]) j++;
                    if (j == pat.Length) return baseOff + i;
                }
                if (r <= 0) return -1;
                keep = pat.Length - 1;
                Array.Copy(buf, len - keep, buf, 0, keep);
                baseOff += len - keep;
            }
        }

        static string Attr(string head, string key)
        {
            string k = key + "=\"";
            int i = head.IndexOf("; " + k, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return null;
            i += 2 + k.Length;
            int j = head.IndexOf('"', i);
            return j < 0 ? null : head.Substring(i, j - i);
        }

        static string SafeName(string n)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
            n = n.Trim().TrimStart('.');
            if (n.Length == 0) n = "file";
            if (n.Length > 120) n = n.Substring(0, 80) + Path.GetExtension(n);
            return n;
        }

        static string Unique(string p)
        {
            if (!File.Exists(p)) return p;
            string dir = Path.GetDirectoryName(p), name = Path.GetFileNameWithoutExtension(p), ext = Path.GetExtension(p);
            for (int i = 2; ; i++)
            {
                string q = Path.Combine(dir, name + " (" + i + ")" + ext);
                if (!File.Exists(q)) return q;
            }
        }

        static string H(string s) { return WebUtility.HtmlEncode(s); }

        string Page(bool ok)
        {
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>");
            sb.Append("<title>").Append(H(L.T("Крапля"))).Append("</title><style>");
            sb.Append("body{font-family:system-ui,-apple-system,Segoe UI,sans-serif;background:#141821;color:#eef2f8;margin:0;padding:20px;}");
            sb.Append("h1{font-size:22px;margin:4px 0 16px}.card{background:#212734;border-radius:18px;padding:16px;margin-bottom:14px}");
            sb.Append("label.pick{display:block;border:2px dashed #4a5570;border-radius:14px;padding:22px;text-align:center;color:#aab4c8}");
            sb.Append("input[type=file]{display:none}textarea{width:100%;box-sizing:border-box;min-height:90px;border-radius:12px;border:0;padding:12px;background:#2c3445;color:#eef2f8;font-size:16px}");
            sb.Append("button{width:100%;margin-top:12px;padding:14px;border:0;border-radius:14px;background:#4fc3f7;color:#062433;font-size:17px;font-weight:600}");
            sb.Append(".ok{background:#1e4d33;color:#b9f5cc}a{color:#8fd3ff;text-decoration:none;display:block;padding:10px 0;border-bottom:1px solid #2c3445}small{color:#8a94a8}#n{margin-top:8px;color:#8fd3ff}");
            sb.Append("</style></head><body><h1>💧 ").Append(H(L.T("Крапля"))).Append("</h1>");
            if (ok) sb.Append("<div class='card ok'>").Append(H(L.T("Надіслано на комп'ютер. Знайдете на «Полиці» острова."))).Append("</div>");
            sb.Append("<form class='card' method='post' action='/").Append(token).Append("/up' enctype='multipart/form-data'>");
            sb.Append("<label class='pick'>").Append(H(L.T("Вибрати фото чи файли"))).Append("<input type='file' name='f' multiple onchange=\"document.getElementById('n').textContent=this.files.length+' ✓'\"><div id='n'></div></label>");
            sb.Append("<p><small>").Append(H(L.T("Або текст — він одразу стане в буфер обміну комп'ютера"))).Append("</small></p><textarea name='text'></textarea>");
            sb.Append("<button type='submit'>").Append(H(L.T("Надіслати на комп'ютер"))).Append("</button></form>");
            var files = ShelfFiles != null ? ShelfFiles() : new string[0];
            bool any = false;
            for (int i = 0; i < files.Length; i++)
            {
                if (!File.Exists(files[i])) continue;
                if (!any) { sb.Append("<div class='card'><b>").Append(H(L.T("Полиця на комп'ютері"))).Append("</b><br><small>").Append(H(L.T("Торкніться, щоб завантажити на телефон"))).Append("</small>"); any = true; }
                sb.Append("<a href='/").Append(token).Append("/f/").Append(i).Append("'>").Append(H(Path.GetFileName(files[i]))).Append("</a>");
            }
            if (any) sb.Append("</div>");
            sb.Append("</body></html>");
            return sb.ToString();
        }
    }
}
