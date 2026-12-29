using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using WindBot.Game.AI;

namespace WindBot.RoomLauncher
{
    internal sealed class Bot
    {
        public string Title { get; set; }
        public string Deck { get; set; }
        public string FileName { get; set; }
        public string Name { get; set; }
        public string Dialog { get; set; }
        public string Badge { get; set; }
        public bool Rush { get; set; }
        public bool Favorite { get; set; }

        public string SearchKey
        {
            get { return Normalize(Title + " " + Deck + " " + Name + " " + Badge); }
        }

        public static string Normalize(string value)
        {
            return Regex.Replace(value, @"[^\p{L}\d]", "").ToUpperInvariant();
        }

        public string Composition()
        {
            int[] counts = new int[3];
            int section = 0;
            foreach (string line in File.ReadLines(Path.Combine("Decks", FileName + ".ydk")))
            {
                string text = line.Trim();
                int id;
                if (text == "#extra")
                    section = 1;
                else if (text == "!side")
                    section = 2;
                else if (int.TryParse(text, out id) && id > 0)
                    counts[section]++;
            }
            return counts[0] + " main   ·   " + counts[1] + " extra   ·   " + counts[2] + " side";
        }
    }

    internal static class Roster
    {
        // Only read named fields from the embedded Solo list. Random pools and
        // "use your deck" prompts are not standalone, fixed-deck opponents.
        private static string Field(string line, string key)
        {
            Match match = Regex.Match(line, @"(?:^|\s)" + key + @"=('[^']+'|""[^""]+""|\S+)(?=\s|$)");
            return match.Groups[1].Value.Trim('\'', '"');
        }

        private static string ShortName(string value)
        {
            // The wire field has 20 UTF-16 units including the terminator.
            if (value.Length <= 19)
                return value;
            return value.Substring(0, char.IsHighSurrogate(value[18]) ? 18 : 19).TrimEnd();
        }

        public static List<Bot> Read()
        {
            var bots = new List<Bot>();
            Assembly client = typeof(DeckAttribute).Assembly;
            var decks = client.GetTypes().Where(t => t.IsDefined(typeof(DeckAttribute), false))
                .ToDictionary(t => t.GetCustomAttribute<DeckAttribute>().Name, StringComparer.Ordinal);
            using (var reader = new StreamReader(client.GetManifestResourceStream("WindBot.SoloRoster")))
            {
                string heading;
                while ((heading = reader.ReadLine()) != null)
                {
                    if (!heading.StartsWith("!", StringComparison.Ordinal))
                        continue;
                    string command = reader.ReadLine();
                    reader.ReadLine();
                    string flags = reader.ReadLine();
                    if (flags == null)
                        throw new InvalidDataException("Incomplete Solo entry " + heading);
                    string deck = Field(command, "Deck");
                    if (deck == "" || flags.Contains("SELECT_DECKFILE"))
                        continue;
                    Type executor;
                    if (!decks.TryGetValue(deck, out executor))
                        throw new InvalidDataException("Unknown Solo deck " + deck);

                    string level = Regex.Match(flags, @"\bAI_(?:LV|RD)(\d+)\b").Groups[1].Value;
                    bots.Add(new Bot
                    {
                        Title = heading.Substring(1).Trim(),
                        Deck = deck,
                        FileName = executor.GetCustomAttribute<DeckAttribute>().File,
                        Name = ShortName(Field(command, "Name")),
                        Dialog = Field(command, "Dialog"),
                        Rush = typeof(RushExecutor).IsAssignableFrom(executor),
                        Badge = level != "" ? "LV " + level : flags.Contains("AI_ANTI_META") ? "ANTI" : "WILD"
                    });
                }
            }

            // Local testing only. Never change Solo eligibility or include the
            // manual test harness in the picker.
            foreach (Type type in decks.Values)
            {
                var deck = type.GetCustomAttribute<DeckAttribute>();
                if (deck.Level != "NotFinished" || bots.Any(bot => bot.Deck == deck.Name))
                    continue;
                string title = Regex.Replace(deck.Name, @"(?<=[a-z])(?=[A-Z])", " ");
                bots.Add(new Bot
                {
                    Title = title,
                    Deck = deck.Name,
                    FileName = deck.File,
                    Name = ShortName(title),
                    Dialog = "default",
                    Rush = typeof(RushExecutor).IsAssignableFrom(type),
                    Badge = "LOCAL"
                });
            }

            return bots.OrderBy(bot => bot.Title, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }
}
