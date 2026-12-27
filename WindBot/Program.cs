using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Net;
using System.Net.Sockets;
using System.Web;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper;

namespace WindBot
{
    public class Program
    {
        private static readonly ThreadLocal<Random> _random = new ThreadLocal<Random>(() =>
        {
            byte[] seed = new byte[sizeof(int)];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create())
                rng.GetBytes(seed);
            return new Random(BitConverter.ToInt32(seed, 0) & int.MaxValue);
        });

        internal static Random Rand
        {
            get { return _random.Value; }
            set { _random.Value = value; }
        }
        internal static bool ServerMode;

        internal static void Main(string[] args)
        {
            // Native opening checks read the redirected log as UTF-8. Preserve
            // symbols that distinguish cards, including the two Yummy stars.
            if (Console.IsOutputRedirected)
                Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true });

            Config.Load(args);
            Logger.SetLogFile(Config.GetString("LogPath"));
            Logger.WriteLine("WindBot starting...");

            string databasePath = Config.GetString("DbPath", "cards.cdb");

            InitDatas(databasePath);

            ServerMode = Config.GetBool("ServerMode", false);

            if (ServerMode)
            {
                // Run in server mode, provide a http interface to create bot.
                int serverPort = Config.GetInt("ServerPort", 2399);
                IPAddress bindAddress;
                if (!IPAddress.TryParse(Config.GetString("ServerBindAddress", "127.0.0.1"), out bindAddress))
                    throw new ArgumentException("ServerBindAddress must be a local IP address.");
                RunAsServer(bindAddress, serverPort);
            }
            else
            {
                // Join the host specified on the command line.
                if (args.Length == 0)
                {
                    Logger.WriteErrorLine("=== WARN ===", null);
                    Logger.WriteLine("No input found, trying to connect to localhost YGOPro host.");
                    Logger.WriteLine("If it fails, the program will quit silently.");
                }
                RunFromArgs();
            }
        }

        public static void InitDatas(string databasePath)
        {
            DecksManager.Init();
            string absolutePath = Path.GetFullPath(databasePath);
            if (!File.Exists(absolutePath))
                // In case windbot is placed in a folder under ygopro folder
                absolutePath = Path.GetFullPath("../" + databasePath);
            if (!File.Exists(absolutePath))
                // In case windbot is placed in a folder under ygopro2 folder
                absolutePath = Path.GetFullPath("../cdb/" + databasePath);
            if (!File.Exists(absolutePath))
            {
                Logger.WriteErrorLine("Can't find cards database file.", null);
                Logger.WriteErrorLine("Please place cards.cdb next to WindBot.exe or Bot.exe .", null);
                System.Environment.Exit(1);
            }
            NamedCardsManager.Init(absolutePath);
        }

        private static void RunFromArgs()
        {
            WindBotInfo Info = new WindBotInfo();
            Info.Name = Config.GetString("Name", Info.Name);
            Info.Deck = Config.GetString("Deck", Info.Deck);
            Info.DeckFile = Config.GetString("DeckFile", Info.DeckFile);
            Info.DeckCode = Config.GetString("DeckCode");
            if (Info.DeckCode != null && Deck.LoadFromCode(Info.DeckCode) == null)
            {
                Logger.WriteErrorLine("Invalid DeckCode for this card database.", null);
                Environment.ExitCode = 1;
                return;
            }
            Info.Dialog = Config.GetString("Dialog", Info.Dialog);
            Info.TraceData = Config.GetString("TraceData", Info.TraceData);
            if (!string.IsNullOrWhiteSpace(Info.TraceData))
                Info.TraceData = Game.AI.Trace.TraceSession.ResolveDirectory(Info.TraceData);
            Info.TraceRoom = Config.GetString("TraceRoom", Info.TraceRoom);
            int traceMatchOrder = Config.GetInt("TraceMatchOrder", 0);
            if (traceMatchOrder > 0)
                Info.TraceMatchOrder = traceMatchOrder;
            Info.Host = Config.GetString("Host", Info.Host);
            Info.Port = Config.GetInt("Port", Info.Port);
            Info.HostInfo = Config.GetString("HostInfo", Info.HostInfo);
            Info.Version = Config.GetInt("Version", Info.Version);
            Info.GoFirst = Config.GetBool("GoFirst", Info.GoFirst);
            Info.Seed = Config.GetInt("Seed", Info.Seed);
            Info.Hand = Config.GetInt("Hand", Info.Hand);
            Info.Debug = Config.GetBool("Debug", Info.Debug);
            Info.Chat = Config.GetBool("Chat", Info.Chat);
            Run(Info);
        }

        [DataContract]
        private sealed class BotEntry
        {
            [DataMember(Name = "deck")]
            public string Deck;
            [DataMember(Name = "name")]
            public string Name;
            [DataMember(Name = "dialog")]
            public string Dialog;
            [DataMember(Name = "format")]
            public string Format;
            [DataMember(Name = "aiLevel", EmitDefaultValue = false)]
            public int? AiLevel;
        }

        [DataContract]
        private sealed class BotCatalog
        {
            [DataMember(Name = "windbots")]
            public readonly List<BotEntry> Bots = new List<BotEntry>();
        }

        private static Dictionary<string, int> ReadSoloLevels()
        {
            // The four-line Solo entries carry the difficulty. DeckAttribute.Level
            // controls registration eligibility and has a different purpose.
            var levels = new Dictionary<string, int>(StringComparer.Ordinal);
            using (var stream = typeof(Program).Assembly.GetManifestResourceStream("WindBot.SoloRoster"))
            {
                if (stream == null) return levels;
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string heading;
                    while ((heading = reader.ReadLine()) != null)
                    {
                        if (!heading.TrimStart().StartsWith("!", StringComparison.Ordinal)) continue;
                        string command = reader.ReadLine();
                        reader.ReadLine(); // Description
                        string flags = reader.ReadLine();
                        if (flags == null) break;
                        if (Regex.IsMatch(flags, @"\bSELECT_DECKFILE\b")) continue;
                        var deck = Regex.Match(command, @"(?:^|\s)Deck=('[^']+'|""[^""]+""|\S+)(?=\s|$)");
                        var rating = Regex.Match(flags, @"(?:^|\s)AI_(?:LV|RD)([1-9][0-9]*)(?=\s|$)");
                        int level;
                        if (deck.Success && rating.Success && int.TryParse(rating.Groups[1].Value, out level))
                            levels[DecksManager.ResolveName(deck.Groups[1].Value.Trim('\'', '"'))] = level;
                    }
                }
            }
            return levels;
        }

        private static byte[] BuildBotCatalog()
        {
            var defaults = new WindBotInfo();
            var catalog = new BotCatalog();
            var levels = ReadSoloLevels();
            foreach (string deck in DecksManager.NormalDeckNames)
            {
                int level;
                catalog.Bots.Add(new BotEntry
                {
                    Name = defaults.Name,
                    Deck = deck,
                    Dialog = defaults.Dialog,
                    Format = DecksManager.IsRushDeck(deck) ? "rush" : "standard",
                    AiLevel = levels.TryGetValue(deck, out level) ? level : (int?)null
                });
            }
            using (var buffer = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(BotCatalog)).WriteObject(buffer, catalog);
                return buffer.ToArray();
            }
        }

        private static void RunAsServer(IPAddress bindAddress, int serverPort)
        {
            byte[] botCatalog = BuildBotCatalog();
            TcpListener mainServer = new TcpListener(bindAddress, serverPort);
            SemaphoreSlim requestSlots = new SemaphoreSlim(16);
            try
            {
                mainServer.Start();
                Logger.WriteLine("WindBot HTTP server listening on " + mainServer.LocalEndpoint + ".");
                while (true)
                {
                    TcpClient client = mainServer.AcceptTcpClient();
                    requestSlots.Wait();
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        using (client)
                        {
                            try
                            {
                                HandleServerRequest(client, botCatalog);
                            }
                            catch (IOException)
                            {
                                // A polling client can disconnect before receiving the response.
                            }
                            catch (Exception ex)
                            {
                                Logger.WriteErrorLine("WindBot HTTP request failed", ex);
                            }
                            finally
                            {
                                requestSlots.Release();
                            }
                        }
                    });
                }
            }
            finally
            {
                mainServer.Stop();
            }
        }

        private static void HandleServerRequest(TcpClient client, byte[] botCatalog)
        {
            client.ReceiveTimeout = 5000;
            client.SendTimeout = 5000;
            NetworkStream stream = client.GetStream();
            int statusCode = 400;
            bool head = false;

            try
            {
                int remaining = 16384;
                Stopwatch elapsed = Stopwatch.StartNew();
                BufferedStream input = new BufferedStream(stream);
                string requestLine = ReadHttpLine(input, ref remaining, elapsed);
                string[] requestParts = requestLine.Split(' ');
                head = requestParts[0] == "HEAD";
                if (requestParts.Length != 3 || !requestParts[1].StartsWith("/", StringComparison.Ordinal)
                    || (requestParts[2] != "HTTP/1.1" && requestParts[2] != "HTTP/1.0"))
                {
                    WriteHttpResponse(stream, 400, head);
                    return;
                }

                while (ReadHttpLine(input, ref remaining, elapsed).Length != 0) { }

                Uri requestUri;
                if (!Uri.TryCreate("http://127.0.0.1" + requestParts[1], UriKind.Absolute, out requestUri))
                {
                    WriteHttpResponse(stream, 400, head);
                    return;
                }

                if (requestUri.AbsolutePath == "/bots" || requestUri.AbsolutePath == "/bots.json")
                {
                    if (requestParts[0] == "GET" || head)
                        WriteHttpResponse(stream, 200, head, botCatalog, deckCode: true);
                    else
                        WriteHttpResponse(stream, 405, false, allow: "GET, HEAD");
                    return;
                }
                if (requestUri.AbsolutePath != "/" && requestUri.AbsolutePath != "/runbot")
                {
                    WriteHttpResponse(stream, 404, head);
                    return;
                }
                if (requestParts[0] != "GET")
                {
                    WriteHttpResponse(stream, 405, head, allow: "GET");
                    return;
                }

                var queryParams = HttpUtility.ParseQueryString(requestUri.Query);
                WindBotInfo Info = new WindBotInfo();
                Info.Name = queryParams.Get("name");
                Info.Deck = queryParams.Get("deck");
                Info.DeckCode = queryParams.Get("deckcode");
                Info.Host = queryParams.Get("host");
                string port = queryParams.Get("port");
                if (port != null)
                    Info.Port = Int32.Parse(port);
                string deckfile = queryParams.Get("deckfile"); // Obsoleted
                string dialog = queryParams.Get("dialog");
                if (dialog != null)
                {
                    if (dialog.Length == 0 || dialog == "." || dialog == ".."
                        || dialog.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
                        throw new ArgumentException("A dialog name is required.");
                    Info.Dialog = dialog;
                }
                string traceData = queryParams.Get("tracedata");
                if (traceData != null)
                {
                    if (!IPAddress.IsLoopback(((IPEndPoint)client.Client.RemoteEndPoint).Address))
                        throw new ArgumentException("Only local launchers may select a trace directory.");
                    Info.TraceData = Game.AI.Trace.TraceSession.ResolveDirectory(traceData);
                }
                string traceRoom = queryParams.Get("traceroom");
                if (traceRoom != null)
                {
                    if (traceRoom.Length > 64)
                        throw new ArgumentException("Trace room is too long.");
                    Info.TraceRoom = traceRoom;
                }
                string traceOrder = queryParams.Get("traceorder");
                if (traceOrder != null)
                {
                    int parsedTraceOrder;
                    if (!Int32.TryParse(traceOrder, out parsedTraceOrder) || parsedTraceOrder <= 0)
                        throw new ArgumentException("Trace order must be a positive integer.");
                    Info.TraceMatchOrder = parsedTraceOrder;
                }
                string version = queryParams.Get("version");
                if (version != null)
                    Info.Version = Int16.Parse(version);
                string password = queryParams.Get("password");
                if (password != null)
                    Info.HostInfo = password;
                string gofirst = queryParams.Get("gofirst");
                if (gofirst != null)
                    Info.GoFirst = bool.Parse(gofirst);
                string seed = queryParams.Get("seed");
                if (seed != null)
                    Info.Seed = int.Parse(seed);
                string hand = queryParams.Get("hand");
                if (hand != null)
                    Info.Hand = Int32.Parse(hand);
                string debug = queryParams.Get("debug");
                if (debug != null)
                    Info.Debug = bool.Parse(debug);
                string chat = queryParams.Get("chat");
                if (chat != null)
                    Info.Chat = bool.Parse(chat);

                if (string.IsNullOrWhiteSpace(Info.Name) || string.IsNullOrWhiteSpace(Info.Host)
                    || port == null || Info.Port < 1 || Info.Port > 65535 || deckfile != null
                    || Info.Hand < 0 || Info.Hand > 3
                    || (Info.DeckCode != null && Deck.LoadFromCode(Info.DeckCode) == null))
                {
                    statusCode = 400;
                }
                else if (Info.Deck != null && !DecksManager.HasDeck(Info.Deck))
                {
                    statusCode = 404;
                }
                else
                {
                    statusCode = 200;
                    Thread workThread = new Thread(new ParameterizedThreadStart(Run));
                    workThread.Start(Info);
                }
            }
            catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is ArgumentException
                || ex is NotSupportedException || ex is InvalidDataException || ex is IOException)
            {
                statusCode = 400;
            }
            catch (Exception ex)
            {
                if (Debugger.IsAttached)
                    throw;
                Logger.WriteErrorLine("Parse Http Request Error", ex);
                statusCode = 500;
            }

            WriteHttpResponse(stream, statusCode, head, deckCode: statusCode == 200);
        }

        private static string ReadHttpLine(Stream stream, ref int remaining, Stopwatch elapsed)
        {
            StringBuilder line = new StringBuilder();
            while (remaining > 0 && elapsed.ElapsedMilliseconds < 5000)
            {
                int value = stream.ReadByte();
                --remaining;
                if (value < 0)
                    throw new EndOfStreamException("HTTP request ended before the headers were complete.");
                if (value == '\n')
                {
                    if (line.Length > 0 && line[line.Length - 1] == '\r')
                        line.Length--;
                    return line.ToString();
                }
                line.Append((char)value);
            }
            throw new InvalidDataException("HTTP request exceeded the header size or time limit.");
        }

        private static void WriteHttpResponse(NetworkStream stream, int statusCode, bool head,
            byte[] body = null, string allow = null, bool deckCode = false)
        {
            string reason = statusCode == 200 ? "OK"
                : statusCode == 400 ? "Bad Request"
                : statusCode == 404 ? "Not Found"
                : statusCode == 405 ? "Method Not Allowed"
                : "Internal Server Error";
            if (body == null)
            {
                string message = statusCode == 200 ? "Bot started." : reason;
                string success = statusCode == 200 ? "true" : "false";
                body = Encoding.UTF8.GetBytes("{\"success\":" + success + ",\"message\":\"" + message + "\"}");
            }
            byte[] response = Encoding.ASCII.GetBytes(
                "HTTP/1.1 " + statusCode + " " + reason + "\r\n" +
                "Content-Type: application/json; charset=utf-8\r\n" +
                "Content-Length: " + body.Length + "\r\n" +
                (deckCode ? "X-WindBot-DeckCode: 1\r\n" : "") +
                (allow != null ? "Allow: " + allow + "\r\n" : "") +
                "Connection: close\r\n" +
                "Cache-Control: no-store\r\n\r\n");
            stream.Write(response, 0, response.Length);
            if (!head)
                stream.Write(body, 0, body.Length);
        }

        private static void Run(object o)
        {
            WindBotInfo info = (WindBotInfo)o;
            if (info.Seed != 0)
                Rand = new Random(info.Seed);
            GameClient.RunSession(info);
        }

        public static FileStream ReadFile(string directory, string filename, string extension)
        {
            string tryfilename = filename + "." + extension;
            string fullpath = Path.Combine(directory, tryfilename);
            if (!File.Exists(fullpath))
                fullpath = filename;
            if (!File.Exists(fullpath))
                fullpath = Path.Combine("../", filename);
            if (!File.Exists(fullpath))
                fullpath = Path.Combine("../deck/", filename);
            if (!File.Exists(fullpath))
                fullpath = Path.Combine("../", tryfilename);
            if (!File.Exists(fullpath))
                fullpath = Path.Combine("../deck/", tryfilename);
            return new FileStream(fullpath, FileMode.Open, FileAccess.Read);
        }
    }
}
