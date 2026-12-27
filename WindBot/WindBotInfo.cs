using System;

namespace WindBot
{
    public class WindBotInfo
    {
        public string Name { get; set; }
        public string Deck { get; set; }
        public string DeckFile { get; set; }
        public string DeckCode { get; set; }
        public string Dialog { get; set; }
        public string TraceData { get; set; }
        public string TraceRoom { get; set; }
        public int? TraceMatchOrder { get; set; }
        public string Host { get; set; }
        public int Port { get; set; }
        public string HostInfo { get; set; }
        public int Version { get; set; }
        public bool GoFirst { get; set; }
        public int Seed { get; set; }
        public int Hand { get; set; }
        public bool Debug { get; set; }
        public bool Chat { get; set; }
        public WindBotInfo()
        {
            Name = "WindBot";
            Deck = null;
            DeckFile = null;
            Dialog = "default";
            TraceData = null;
            TraceRoom = null;
            TraceMatchOrder = null;
            Host = "127.0.0.1";
            Port = 7911;
            HostInfo = "";
            Version = 0x1362;
            Hand = 0;
            Debug = false;
            Chat = true;
        }
    }
}
