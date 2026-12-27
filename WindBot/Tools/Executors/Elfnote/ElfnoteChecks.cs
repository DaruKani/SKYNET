// From a WindBot output directory in a Visual Studio Developer PowerShell:
// csc /langversion:6 /r:WindBot.exe /out:ElfnoteChecks.exe <path-to-this-file>
// .\ElfnoteChecks.exe <absolute-path-to-DeckWorkshop\Data\standard\cards.cdb>
// Synthetic observations only. The server supplies the legal offers in a duel.
using System;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using C = WindBot.Game.AI.Decks.ElfnoteExecutor.CardId;
using L = YGOSharp.OCGWrapper.Enums.CardLocation;

internal static class ElfnoteChecks
{
    private static Duel _duel;
    private static GameAI _ai;
    private static int _checks;

    private static void Start()
    {
        _duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1 };
        string[] lines = File.ReadAllLines("Decks/AI_Elfnote.ydk");
        var main = lines.TakeWhile(x => x != "#extra").Where(x => x.Length > 0 && char.IsDigit(x[0]))
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        var extra = lines.SkipWhile(x => x != "#extra").Skip(1).TakeWhile(x => x != "!side")
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        if (main.Count != 40 || extra.Count != 15 || main.Concat(extra).Contains(null))
            throw new Exception("Elfnote deck mismatch");
        _duel.Fields[0].Init(40, 0, 0);
        _duel.Fields[0].SetInitialDeck(main);
        _duel.Fields[1].Init(40, 0, 1);
        _duel.Fields[0].LifePoints = _duel.Fields[1].LifePoints = 8000;
        foreach (NamedCard card in extra)
            _duel.Fields[0].ExtraDeck.Add(Card(card.Id, L.Extra));
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false }), _duel);
        _ai.Executor = new ElfnoteExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static ClientCard Card(int id, L loc, int player = 0)
    {
        var card = new ClientCard(id, loc, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        foreach (string key in new[] { "Type", "Level", "Attack", "Defense", "Race", "Attribute" })
            typeof(ClientCard).GetProperty(key).SetValue(card, card.Data.GetType().GetProperty(key).GetValue(card.Data));
        return card;
    }

    private static ClientCard Put(int id, L loc, int seq = 0, int player = 0)
    {
        ClientCard card = Card(id, loc, player);
        _duel.AddCard(loc, card, player, seq, card.Position, id);
        return card;
    }

    private static void Link(ClientCard card, int offset = 0)
    {
        _duel.SolvingChainIndex = 0;
        _ai.OnChaining(card, card.Controller);
        _duel.LastChainPlayer = card.Controller;
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + offset));
    }

    private static void End()
    {
        _ai.OnChainEnd();
        _duel.SolvingChainIndex = 0;
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.LastChainPlayer = -1;
        _duel.NegatedChainIndexList.Clear();
    }

    private static int Pick(int hint, L location, params int[] ids)
    {
        return _ai.OnSelectCard(ids.Select(id => Card(id, location)).ToList(), 1, 1, hint, false).Single().Id;
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("OK " + name);
        _checks++;
    }


    private static void BaronneTargets()
    {
        Start();
        ClientCard baronne = Put(C.BaronneDeFleur, L.MonsterZone);
        Check(!_ai.OnSelectEffectYn(baronne, baronne.Id * 16), "Hold destruction without a target");
        ClientCard low = Put(89631139, L.MonsterZone, 0, 1);
        ClientCard high = Put(C.CrystalWing, L.MonsterZone, 1, 1);
        Check(_ai.OnSelectEffectYn(baronne, baronne.Id * 16), "Activate destruction with targets");
        Link(baronne);
        var executor = (ElfnoteExecutor)_ai.Executor;
        Check(_ai.OnSelectCard(new[] { low, high }, 1, 1, HintMsg.Destroy, false).Single() == high,
            "Best target remains selectable until the actual offer");
        Check(!executor.GetNormalEnemyTargetList().Contains(high), "Reserve chosen target");
        End();
        Check(executor.GetNormalEnemyTargetList().Contains(high), "Release reservations after chain");
        Link(baronne);
        Check(_ai.OnSelectCard(new[] { low }, 1, 1, HintMsg.Destroy, false).Single() == low,
            "Choose legal alternative if preferred target is gone");
        Check(executor.GetNormalEnemyTargetList().Contains(high), "No reservation for an absent target");
        End();
    }

    private static void MediusChoices()
    {
        Start();
        var medius = Put(C.MediusTheInnocent, L.MonsterZone);
        Link(medius);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.OperateCard, L.Deck, C.WhitePendulum, C.JailChicken) == C.JailChicken,
            "Summon Power Patron for Hyper Librarian");
        Check(_ai.OnSelectOption(new[] { 1190, 1152 }) == 1, "Special Summon the tuner");
        End();
        foreach (int scale in new[] { C.WhitePendulum, C.MixedHellGod })
        {
            Link(medius);
            _duel.SolvingChainIndex = 1;
            Check(Pick(HintMsg.OperateCard, L.Deck, scale) == scale, "Accept offered scale " + scale);
            Check(_ai.OnSelectOption(new[] { 1152, 1190 }) == 1, "Add scale to hand " + scale);
            End();
        }
        Link(medius);
        _duel.SolvingChainIndex = 1;
        Pick(HintMsg.OperateCard, L.Deck, C.WhitePendulum);
        _ai.OnChainSolved(1);
        End();
        Link(medius);
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectOption(new[] { 1190, 1152 }) == 1, "Do not reuse previous selection");
        End();
    }

    private static void ReginaSequence()
    {
        Start();
        ClientCard regina = Put(C.ElvenotesWind, L.MonsterZone, 2);
        Put(C.GreenField, L.SpellZone);
        Put(C.ElvenotesBlue, L.Grave);
        Put(C.ElvenotesRed, L.MonsterZone, 1);
        ClientCard patron = Put(C.JailChicken, L.MonsterZone, 0);
        var executor = (ElfnoteExecutor)_ai.Executor;
        _duel.MainPhase.ActivableCards.Add(patron);
        Check(!executor.White7SpSummon(), "Preserve Regina when Patron can increase her level");
        Check(_ai.OnSelectEffectYn(patron, patron.Id * 16), "Activate Patron before Strelitzia");
        Link(patron);
        _duel.SolvingChainIndex = 1;
        Check(!_ai.OnSelectYesNo(patron.Id * 16 + 2), "Decline the Elfnote-only Synchro prompt");
        _ai.OnChainSolved(1);
        End();

        Start();
        Put(C.ElvenotesWind, L.MonsterZone, 2);
        Put(C.GreenField, L.SpellZone);
        Put(C.ElvenotesRed, L.MonsterZone, 1);
        patron = Put(C.JailChicken, L.MonsterZone, 0);
        executor = (ElfnoteExecutor)_ai.Executor;
        Check(_ai.OnSelectEffectYn(patron, patron.Id * 16), "Retry the same line in a fresh duel");
        Link(patron);
        _duel.SolvingChainIndex = 1;
        _duel.NegatedChainIndexList.Add(1);
        _ai.OnChainSolved(1);
        End();
        _duel.MainPhase.ActivableCards.Clear();
        Check(executor.White7SpSummon(), "Negated level increase falls back to Strelitzia");

        Start();
        regina = Put(C.ElvenotesWind, L.MonsterZone, 2);
        typeof(ClientCard).GetProperty("Level").SetValue(regina, 9);
        Put(C.GreenField, L.SpellZone);
        Put(C.RedField, L.SpellZone, 1);
        Put(C.CrystalWing, L.MonsterZone, 5);
        Put(C.JailChicken, L.MonsterZone, 1);
        executor = (ElfnoteExecutor)_ai.Executor;
        _duel.MainPhase.SpecialSummonableCards.Add(Card(C.BaronneDeFleur, L.Extra));
        Check(!executor.White10SpSummon(), "Preserve 9+1 for an offered Baronne");
        Check(executor.BaronneSpSummon(), "Summon Baronne alongside Crystal Wing");
        _duel.MainPhase.SpecialSummonableCards.Clear();
        Check(executor.White10SpSummon(), "Keep June Pride if Baronne is unavailable");

        Start();
        ClientCard lucina = Put(C.ElvenotesRed, L.MonsterZone, 0);
        ClientCard fortuna = Put(C.ElvenotesYellow, L.MonsterZone, 2);
        Put(C.BaronneDeFleur, L.MonsterZone, 5);
        Put(C.JailChicken, L.Grave);
        ClientCard rhapsodia = Put(C.RedField, L.SpellZone);
        Link(rhapsodia);
        Check(_ai.OnSelectCard(new[] { lucina, fortuna }, 1, 1, HintMsg.ToGrave, false).Single() == fortuna,
            "Send Fortuna to revive FIRE Power Patron");
        End();
    }

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args.Single());
        BaronneTargets();
        MediusChoices();
        ReginaSequence();
        Console.WriteLine("Passed " + _checks + " Elfnote synthetic checks");
    }
}
