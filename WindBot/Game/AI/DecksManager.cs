using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace WindBot.Game.AI
{
    public static class DecksManager
    {
        private class DeckInstance
        {
            public string Deck { get; private set; }
            public Type Type { get; private set; }
            public string Level { get; private set; }

            public DeckInstance(string deck, Type type, string level)
            {
                Deck = deck;
                Type = type;
                Level = level;
            }
        }

        private static Dictionary<string, DeckInstance> _decks;
        private static List<DeckInstance> _list;

        // Resolve old launch commands without adding a second entry to the random pool.
        private static readonly Dictionary<string, string> DeckAliases = new Dictionary<string, string>
        {
            { "Agents1103", "Agents" },
            { "BE2025", "Blue-Eyes_2025" },
            { "Chaos408", "Chaos" },
            { "GoodStuff506", "ClassicGoodStuff" },
            { "HeroBeat1103", "HeroBeat" },
            { "LSixSamurai", "LegendarySixSamurai" },
            { "Monarch506", "Monarch" },
            { "Neko", "Yummy" },
            { "RitualArt506", "AdvancedRitualArt" },
            { "Shaddoll2025", "Shaddoll_2025" },
            { "SirokamiDarkMagician", "DarkMagicianTheDragonKnight" },
            { "SixSamurai506", "SixSamurai" },
            { "TimeWizard", "DarkTimeWizard" },
            { "Umi", "Kairyu-Shin" },
            { "Zombie506", "ZombieSwarm" },
            { "ST1732", "Cyberse" }
        };

        // The Solo menus use spaces in the two year labels. Other deck names
        // containing spaces are independent registrations.
        private static readonly Dictionary<string, string> SoloNames = new Dictionary<string, string>
        {
            { "Blue-Eyes 2025", "Blue-Eyes_2025" },
            { "Shaddoll 2025", "Shaddoll_2025" }
        };

        internal static string ResolveName(string name)
        {
            string canonical;
            if (name != null && (DeckAliases.TryGetValue(name, out canonical) || SoloNames.TryGetValue(name, out canonical)))
                return canonical;
            return name;
        }

        public static void Init()
        {
            _decks = new Dictionary<string, DeckInstance>();

            Assembly asm = Assembly.GetExecutingAssembly();
            Type[] types = asm.GetTypes();
            
            foreach (Type type in types)
            {
                MemberInfo info = type;
                object[] attributes = info.GetCustomAttributes(false);
                foreach (object attribute in attributes)
                {
                    if (attribute is DeckAttribute)
                    {
                        DeckAttribute deck = (DeckAttribute)attribute;
                        _decks.Add(deck.Name, new DeckInstance(deck.File, type, deck.Level));
                    }
                }
            }

            _list = new List<DeckInstance>();
            _list.AddRange(_decks.Values);

            Logger.WriteLine("Decks initialized, " + _decks.Count + " found.");
        }

        public static Executor Instantiate(GameAI ai, Duel duel)
        {
            DeckInstance infos;

            string deck = ResolveName(ai.Game.Deck);

            if (deck == null || !_decks.TryGetValue(deck, out infos))
            {
                do
                {
                    infos = _list[Program.Rand.Next(_list.Count)];
                }
                while (infos.Level != "Normal");
            }

            Executor executor = (Executor)Activator.CreateInstance(infos.Type, ai, duel);
            executor.Deck = infos.Deck;
            return executor;
        }

        public static bool HasDeck(string name)
        {
            return name != null && _decks.ContainsKey(ResolveName(name));
        }

        internal static IEnumerable<string> NormalDeckNames
        {
            get
            {
                return _decks.Where(pair => pair.Value.Level == "Normal")
                    .Select(pair => pair.Key).OrderBy(name => name, StringComparer.Ordinal);
            }
        }

        internal static bool IsRushDeck(string name)
        {
            return typeof(RushExecutor).IsAssignableFrom(_decks[ResolveName(name)].Type);
        }
    }
}
