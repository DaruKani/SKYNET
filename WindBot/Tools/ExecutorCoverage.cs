// Standalone probe built by executor_coverage.py. No server, duel or predicate execution.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

internal static class ExecutorCoverage
{
    private static object Registration(Type deck, CardExecutor entry, int index)
    {
        MethodInfo method = entry.Func == null ? null : entry.Func.Method;
        Type owner = method == null ? null : method.DeclaringType;
        // A compiler-generated closure still belongs to the enclosing executor.
        while (owner != null && owner.IsNested)
            owner = owner.DeclaringType;

        string predicate = method == null ? "unconditional" : owner == deck ? "dedicated" : "shared";
        if (owner == typeof(Executor) && method.Name == "DefaultNoExecutor")
            predicate = "fallback";

        bool control = entry.Type == ExecutorType.Surrender ||
            entry.Type == ExecutorType.GoToBattlePhase || entry.Type == ExecutorType.GoToMainPhase2 ||
            entry.Type == ExecutorType.GoToEndPhase;
        return new
        {
            order = index + 1,
            action = entry.Type.ToString(),
            scope = control ? "control" : entry.CardId == -1 ? "wildcard" : "card",
            id = entry.CardId,
            predicate,
            owner = owner == null ? null : owner.Name,
            method = method == null ? null : method.Name
        };
    }

    private static IEnumerable<object> Printings(IEnumerable<NamedCard> cards, string zone)
    {
        foreach (var group in cards.GroupBy(c => c.Id))
        {
            NamedCard raw = group.First();
            // The same lookup as actual offers. A rule-name alias alone never merges handlers.
            var card = new ClientCard(raw.Id, CardLocation.Deck, 0);
            yield return new
            {
                zone,
                copies = group.Count(),
                printedId = raw.Id,
                id = card.Id,
                name = raw.Name,
                types = Enum.GetValues(typeof(CardType)).Cast<CardType>()
                    .Where(flag => (raw.Type & (int)flag) != 0).Select(flag => flag.ToString()).ToArray()
            };
        }
    }

    private static object Inspect(Type type, DeckAttribute deck)
    {
        var game = new GameClient(new WindBotInfo { Deck = deck.Name, Dialog = "default" });
        var duel = new Duel();
        var ai = new GameAI(game, duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        if (!DecksManager.HasDeck(deck.Name) || ai.Executor.GetType() != type || ai.Executor.Deck != deck.File)
            throw new InvalidDataException("Unexpected executor for " + deck.Name);

        IEnumerable<object> cards = Enumerable.Empty<object>();
        if (deck.Level != "Manual")
        {
            Deck list = Deck.Load(deck.File);
            if (list == null || list.Cards.Count == 0)
                throw new InvalidDataException("Cannot load " + deck.File);
            cards = Printings(list.Cards, "main").Concat(Printings(list.ExtraCards, "extra"))
                .Concat(Printings(list.SideCards, "side"));
        }
        var overrides = type.GetMethods(BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(m => m.IsVirtual && m.GetBaseDefinition().DeclaringType != type)
            .Select(m => m.Name).Distinct().OrderBy(n => n, StringComparer.Ordinal);
        return new
        {
            name = deck.Name,
            level = deck.Level,
            file = deck.Level == "Manual" ? null : deck.File + ".ydk",
            executor = type.Name,
            overrides = overrides.ToArray(),
            registrations = ai.Executor.Executors.Select((e, i) => Registration(type, e, i)).ToArray(),
            printings = cards.ToArray()
        };
    }

    private static void Main(string[] args)
    {
        Config.Load(new string[0]);
        Program.InitDatas(args[0]);
        var rows = new List<object>();
        foreach (Type type in typeof(DecksManager).Assembly.GetTypes())
        {
            if (typeof(RushExecutor).IsAssignableFrom(type) != (args[1] == "rush"))
                continue;
            foreach (DeckAttribute deck in type.GetCustomAttributes(typeof(DeckAttribute), false))
                rows.Add(Inspect(type, deck));
        }
        var serializer = new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue };
        File.WriteAllText(args[2], serializer.Serialize(rows));
    }
}
