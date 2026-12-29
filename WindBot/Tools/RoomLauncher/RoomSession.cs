using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.Network.Enums;
using YGOSharp.OCGWrapper;

namespace WindBot.RoomLauncher
{
    internal sealed class RoomSession
    {
        // The card database is process-wide. The window locks the format until
        // all of its clients have returned from RunSession, including cleanup.
        private static readonly object DatabaseLock = new object();
        private static string _database;
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly WindBotInfo _info;
        private readonly bool _rush;
        private bool _leaving;
        private bool _finished;

        public bool Failed { get { return !_leaving && !_finished; } }

        public RoomSession(Bot bot, string host, int port, string password)
        {
            _rush = bot.Rush;
            _info = new WindBotInfo
            {
                Deck = bot.Deck,
                Name = bot.Name,
                Dialog = bot.Dialog,
                Host = host,
                Port = port,
                HostInfo = password
            };
        }

        public void Leave()
        {
            _leaving = true;
            _stop.Cancel();
        }

        public async Task<string> Play(IProgress<string> progress)
        {
            try
            {
                string result = await Task.Run(() => Connect(progress));
                return _leaving ? "Left the room." : result;
            }
            finally
            {
                _stop.Dispose();
            }
        }

        private string Connect(IProgress<string> progress)
        {
            if (!DecksManager.HasDeck(_info.Deck))
                return "Unknown deck. Rebuild the launcher.";
            string path = Path.GetFullPath(Path.Combine(_rush ? "rush" : "standard", "cards.cdb"));
            lock (DatabaseLock)
            {
                if (_database != path)
                {
                    _database = null;
                    NamedCardsManager.Init(path);
                    _database = path;
                }
            }

            if (_stop.IsCancellationRequested)
                return "Cancelled.";
            bool joined = false;
            bool rejected = false;
            string result = "Could not start. Check the host name and deck files.";
            _stop.CancelAfter(TimeSpan.FromSeconds(15));
            GameClient.RunSession(_info, client =>
            {
                result = "Cannot connect. Check the host and port.";
                client.Connection.Connected += () =>
                {
                    result = "Room closed the connection. Check the password and free seats.";
                    progress.Report("Joining");
                };
                // GameBehavior has already handled the packet. Only use the
                // message name, without reading or rewinding any packet data.
                client.Connection.PacketReceived += packet =>
                {
                    if (client.CurrentSTOCMessage == nameof(StocMessage.ErrorMsg))
                    {
                        rejected = true;
                        result = joined ? "Room rejected the bot. Check deck rules." :
                            "Join rejected. Check the password, room and version.";
                        progress.Report("Rejected");
                        _stop.Cancel();
                    }
                    else if (!rejected && client.CurrentSTOCMessage == nameof(StocMessage.JoinGame))
                    {
                        joined = true;
                        _stop.CancelAfter(Timeout.Infinite);
                        result = "Disconnected from the room.";
                        progress.Report("In room");
                    }
                    else if (!rejected && client.CurrentSTOCMessage == nameof(StocMessage.DuelStart))
                        progress.Report("Dueling");
                    else if (!rejected && client.CurrentSTOCMessage == nameof(StocMessage.DuelEnd))
                    {
                        _finished = true;
                        result = "Duel finished.";
                    }
                };
            }, _stop.Token);
            if (!rejected && !joined && _stop.IsCancellationRequested)
                return "No reply from the room after 15 seconds.";
            return result;
        }
    }
}
