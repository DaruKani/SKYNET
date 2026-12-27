// Compile against the built WindBot.exe, place the check executable beside it
// and pass the Standard cards.cdb path and the AI_Chimera.ydk path, in that order.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

internal static class ChimeraChecks
{
    private const int Mirror = 28954097, Wing = 55461744, Coatl = 92565383, Gazelle = 23076639;
    private const int Fusion = 63136489, Poly = 24094653, Patchwork = 34773082, Imp = 61173621;
    private const int King = 1769875, Berfomet = 69601012, Guardian = 11321089, Apprentice = 58143852;
    private const int Tao = 34541543, Abyss = 84478195, Lars = 35103106, Droll = 94145021, MaxxC = 23434538;
    private const int Dragostapelia = 69946549, IllusionBeast = 38264974, FlyingBeast = 4796100;
    private const int Ash = 14558127, Called = 24224830, Imperm = 10045474, Duster = 18144506;
    private static Deck _deck;
    private static GameAI _ai;
    private static Duel _duel;
    private static ClientField _bot;
    private static int _checks;

    private static void Check(bool success, string name)
    {
        if (!success)
            throw new InvalidOperationException(name);
        Console.WriteLine("PASS " + name);
        _checks++;
    }

    private static ClientCard Card(int id, CardLocation zone = CardLocation.Deck, int player = 0)
    {
        ClientCard card = new ClientCard(id, zone, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        if (card.Data != null && zone == CardLocation.MonsterZone)
        {
            foreach (string field in new[] { "Type", "Level", "Attack", "Race", "Attribute" })
                typeof(ClientCard).GetProperty(field).SetValue(card, typeof(NamedCard).GetProperty(field).GetValue(card.Data));
        }
        return card;
    }

    private static void Start(params int[] hand)
    {
        _duel = new Duel { IsNewRule = true, IsNewRule2020 = true, Turn = 1, Phase = DuelPhase.Main1 };
        _bot = _duel.Fields[0];
        _bot.Init(_deck.Cards.Count - hand.Length, 0, 0);
        _duel.Fields[1].Init(35, 15, 1);
        var remaining = _deck.Cards.ToList();
        foreach (int id in hand)
        {
            _bot.Hand.Add(Card(id, CardLocation.Hand));
            remaining.Remove(remaining.First(c => Card(c.Id).Id == id));
        }
        _bot.SetInitialDeck(remaining);
        foreach (var card in _deck.ExtraCards)
            _bot.ExtraDeck.Add(Card(card.Id, CardLocation.Extra));
        _ai = new GameAI(new GameClient(new WindBotInfo { Deck = "Chimera", Dialog = "default", Chat = false }), _duel);
        _ai.Executor = DecksManager.Instantiate(_ai, _duel);
    }

    private static void Chain(ClientCard card, int offset = 0)
    {
        _ai.OnChaining(card, card.Controller);
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + offset));
        _duel.LastChainPlayer = card.Controller;
    }

    private static void End()
    {
        _ai.OnChainEnd();
        _duel.SolvingChainIndex = 0;
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.ChainTargets.Clear();
        _duel.NegatedChainIndexList.Clear();
        _duel.LastChainPlayer = -1;
    }

    private static ClientCard Pick(int hint, params ClientCard[] cards)
    {
        return _ai.OnSelectCard(cards, 1, 1, hint, false).Single();
    }

    private static bool Accept(ClientCard card, int offset = 0)
    {
        return _ai.OnSelectEffectYn(card, card.Id * 16 + offset);
    }

    private static void MirrorLine()
    {
        Start(Mirror);
        Check(_ai.Executor is ChimeraExecutor && _ai.Executor.Deck == "AI_Chimera", "registration");
        ClientCard mirror = _bot.MonsterZone[0] = Card(Mirror, CardLocation.MonsterZone);
        _bot.Hand.Clear();
        Check(Accept(mirror), "Mirror tributes for a starter");
        Chain(mirror);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Gazelle), Card(Wing)).Id == Wing, "Mirror summons Wing");
        End();
        ClientCard wing = _bot.MonsterZone[0] = Card(Wing, CardLocation.MonsterZone);
        ClientCard mirrorGy = Card(Mirror, CardLocation.Grave);
        _bot.Graveyard.Add(mirrorGy);
        Chain(wing);
        _duel.SolvingChainIndex = 1;
        var both = _ai.OnSelectCard(new[] { Card(Gazelle), Card(Gazelle), Card(Fusion) }, 1, 2, HintMsg.AddToHand, false);
        Check(both.Count == 2 && both.Select(c => c.Id).Distinct().Count() == 2, "Wing takes two different names");
        Check(_ai.OnSelectCard(new[] { Card(Gazelle) }, 0, 1, HintMsg.AddToHand, true).Count == 1,
            "Wing continues SelectSubGroup after its first pick");
        End();
        ClientCard gazelle = Card(Gazelle, CardLocation.Hand);
        ClientCard fusion = Card(Fusion, CardLocation.Hand);
        _bot.Hand.Add(gazelle);
        _bot.Hand.Add(fusion);
        Check(Accept(fusion), "Fusion accepts a complete King pair");
        Chain(fusion);
        Chain(Card(MaxxC, CardLocation.Hand, 1));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Berfomet, CardLocation.Extra), Card(King, CardLocation.Extra)).Id == King,
            "resolving link wins over opponent's latest link");
        ClientCard decoy = Card(Imp, CardLocation.Hand);
        Check(Pick(HintMsg.FusionMaterial, decoy, wing) == wing && Pick(HintMsg.FusionMaterial, decoy, gazelle) == gazelle,
            "separate Fusion material prompts keep Wing and Gazelle");
        End();
        _bot.Hand.Clear();
        _bot.MonsterZone[0] = Card(King, CardLocation.MonsterZone);
        ClientCard wingGy = Card(Wing, CardLocation.Grave);
        ClientCard gazelleGy = Card(Gazelle, CardLocation.Grave);
        Check(_ai.OnSelectChain(new[] { _bot.MonsterZone[0], wingGy, gazelleGy },
            new[] { King * 16, Wing * 16 + 1, Gazelle * 16 + 1 }, new[] { false, false, false }) == 2,
            "Gazelle begins King trigger chain");
        Chain(gazelleGy, 1);
        Chain(wingGy, 1);
        Check(Pick(HintMsg.SpSummon, Card(Coatl, CardLocation.Grave), mirrorGy) == mirrorGy, "Wing targets Mirror before resolution");
        Chain(_bot.MonsterZone[0]);
        _duel.SolvingChainIndex = 1;
        _bot.MonsterZone[1] = Card(Mirror, CardLocation.MonsterZone);
        Check(Pick(HintMsg.AddToHand, Card(Apprentice), Card(Coatl)).Id == Coatl, "Mirror line gets Coatl protection");
        End();
        Chain(Card(Fusion, CardLocation.Grave), 1);
        Check(_ai.Executor.OnSelectOption(new[] { Fusion * 16 + 3, Fusion * 16 + 2 }) == 1, "Fusion recovers by offered index");
        End();
        _bot.Hand.Add(Card(Mirror, CardLocation.Hand));
        Check(!Accept(fusion) && !_ai.HaveSelectedCards(), "holds recovered Fusion for opponent turn");
    }

    private static void StarterAndRecovery()
    {
        Start(Apprentice, Imp, MaxxC);
        _duel.MainPhase.SpecialSummonableCards.Add(_bot.Hand[0]);
        Check(_ai.OnSelectIdleCmd(_duel.MainPhase).Action == MainPhaseAction.MainAction.SpSummon
            && Pick(HintMsg.Discard, _bot.Hand[2], _bot.Hand[1]).Id == Imp,
            "Apprentice uses Imp as a live discard");
        Chain(Card(Apprentice, CardLocation.MonsterZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Tao), Card(Mirror), Card(Coatl)).Id == Coatl, "Apprentice finds Coatl");
        End();
        Start(Coatl);
        Chain(_bot.Hand[0]);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Gazelle), Card(Mirror)).Id == Mirror, "lone Coatl finds Mirror");
        End();
        Start(Wing);
        _bot.MonsterZone[0] = Card(Apprentice, CardLocation.MonsterZone);
        _duel.MainPhase.SummonableCards.Add(_bot.Hand[0]);
        _duel.MainPhase.CanEndPhase = true;
        Check(_ai.OnSelectIdleCmd(_duel.MainPhase).Action == MainPhaseAction.MainAction.Summon,
            "spent Apprentice pays for Wing after its search was stopped");
        _bot.MonsterZone[0] = Card(Lars, CardLocation.MonsterZone);
        Check(_ai.OnSelectIdleCmd(_duel.MainPhase).Action == MainPhaseAction.MainAction.ToEndPhase,
            "Wing will not tribute Lars");
        Start(Imp, Fusion);
        Chain(Card(Wing, CardLocation.MonsterZone));
        End();
        Chain(Card(Mirror, CardLocation.MonsterZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Wing), Card(Gazelle)).Id == Gazelle, "Mirror finds missing Beast after Wing was used");
        End();
        _ai.OnNewTurn();
        Chain(Card(Mirror, CardLocation.MonsterZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Gazelle), Card(Wing)).Id == Wing, "Wing search resets next turn");
        End();
        Start(Gazelle, Imp, Fusion);
        Check(_ai.OnSelectChain(new[] { _bot.Hand[2] }, new[] { Fusion * 16 }, new[] { false }, 0) == -1
            && !_ai.HaveSelectedCards(), "early free-chain prompt waits for the idle menu");
        ClientCard active = _bot.MonsterZone[0] = Card(Gazelle, CardLocation.MonsterZone);
        _bot.Hand.RemoveAt(0);
        Chain(Card(Imperm, CardLocation.SpellZone, 1));
        _duel.ChainTargets.Add(active);
        Check(Accept(_bot.Hand[1]), "Fusion dodges targeting negation with the available pair");
        End();
    }

    private static void PureAndPatchwork()
    {
        Start(Mirror, Gazelle, Fusion);
        ClientCard mirror = _bot.Hand[0], gazelle = _bot.Hand[1], fusion = _bot.Hand[2];
        _duel.MainPhase.SummonableCards.Add(mirror);
        _duel.MainPhase.SummonableCards.Add(gazelle);
        gazelle.ActionIndex[0] = 1;
        Check(_ai.OnSelectIdleCmd(_duel.MainPhase).Index == 1, "Gazelle normal summon ahead of Mirror");
        Chain(fusion);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(King, CardLocation.Extra), Card(Berfomet, CardLocation.Extra)).Id == Berfomet,
            "Gazelle plus Mirror predicts Berfomet");
        End();
        _bot.Hand.Clear();
        _bot.Graveyard.Add(Card(Mirror, CardLocation.Grave));
        ClientCard berfomet = _bot.MonsterZone[0] = Card(Berfomet, CardLocation.MonsterZone);
        Chain(berfomet);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.ToGrave, Card(Abyss), Card(Tao)).Id == Tao, "Berfomet sends Tao for Mirror");
        End();
        _bot.MonsterZone[1] = Card(Mirror, CardLocation.MonsterZone);
        _bot.MonsterZone[2] = Card(Apprentice, CardLocation.MonsterZone);
        _duel.MainPhase = new MainPhase();
        _duel.MainPhase.SpecialSummonableCards.Add(Card(Lars, CardLocation.Extra));
        _duel.MainPhase.ActivableCards.Add(_bot.MonsterZone[1]);
        _duel.MainPhase.ActivableDescs.Add(Mirror * 16);
        _duel.MainPhase.ActivableIndexes.Add(0);
        Check(_ai.OnSelectIdleCmd(_duel.MainPhase).Action == MainPhaseAction.MainAction.SpSummon,
            "Lars before the Wing search locks summons");
        var xyz = _ai.OnSelectCard(new[] { Card(King, CardLocation.MonsterZone), _bot.MonsterZone[2], berfomet },
            2, 2, HintMsg.XyzMaterial, false);
        Check(xyz.Count == 2 && xyz.Contains(berfomet) && xyz.Contains(_bot.MonsterZone[2]),
            "Lars takes Apprentice and Berfomet, preserving King");

        Start(Fusion, Gazelle, Imp, Poly);
        Chain(_bot.Hand[0]);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Berfomet, CardLocation.Extra), Card(King, CardLocation.Extra)).Id == King,
            "Patchwork opens with Gazelle and Imp into King");
        End();
        Start(Poly, Mirror, Fusion);
        _bot.MonsterZone[0] = Card(King, CardLocation.MonsterZone);
        Check(!Accept(_bot.Hand[2]) && Accept(_bot.Hand[0]), "King and Mirror spend Poly and preserve Fusion");
        Chain(_bot.Hand[0]);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(IllusionBeast, CardLocation.Extra), Card(Berfomet, CardLocation.Extra)).Id == Berfomet,
            "Patchwork second Fusion sets up Berfomet");
        End();
        Chain(Card(Tao, CardLocation.Grave));
        Check(Pick(HintMsg.SpSummon, Card(Apprentice, CardLocation.Grave), Card(Mirror, CardLocation.Grave)).Id == Mirror,
            "Tao revives Mirror instead of an unrelated Illusion");
        End();
        Start(Patchwork, Apprentice, Fusion, Mirror);
        _duel.MainPhase.SpecialSummonableCards.Add(_bot.Hand[1]);
        Check(_ai.OnSelectIdleCmd(_duel.MainPhase).Action == MainPhaseAction.MainAction.SpSummon
            && Pick(HintMsg.Discard, _bot.Hand[2], _bot.Hand[0], _bot.Hand[3]).Id == Patchwork
            && !_ai.HaveSelectedCards(), "Apprentice discards spare Patchwork once");
    }

    private static void Interruptions()
    {
        Start(Gazelle, Wing, Fusion);
        ClientCard fusion = _bot.Hand[2];
        Check(Accept(fusion), "initial Fusion pair exists");
        _bot.Hand.RemoveAt(1);
        Check(!Accept(fusion) && !_ai.HaveSelectedCards(), "missing material retires prediction without a queued choice");
        Chain(fusion);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Berfomet, CardLocation.Extra)).Id == Berfomet, "interrupted Fusion only chooses offered Extra card");
        End();
        Chain(Card(Droll, CardLocation.Hand, 1));
        _duel.SolvingChainIndex = 1;
        _ai.OnChainSolved(1);
        End();
        ClientCard coatl = Card(Coatl, CardLocation.Hand);
        Check(!Accept(coatl) && !_ai.HaveSelectedCards(), "Droll prevents a wasted Coatl discard");
        _ai.OnNewTurn();
        Check(Accept(coatl), "search restriction resets next turn");
        Chain(Card(MaxxC, CardLocation.Hand, 1));
        _duel.SolvingChainIndex = 1;
        _duel.NegatedChainIndexList.Add(1);
        _ai.OnChainSolved(1);
        End();
        ClientCard wing = Card(Wing, CardLocation.Grave);
        Check(Accept(wing, 1), "negated Maxx C allows revival");
        Chain(Card(MaxxC, CardLocation.Hand, 1));
        _duel.SolvingChainIndex = 1;
        _ai.OnChainSolved(1);
        End();
        Check(!Accept(wing, 1), "resolved Maxx C skips the extra revival");
        _bot.MonsterZone[0] = Card(King, CardLocation.MonsterZone);
        Chain(coatl);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Mirror), Card(Gazelle)).Id == Gazelle, "Maxx C line saves Gazelle for next turn");
        End();
        _ai.OnNewTurn();
        Check(Accept(wing, 1), "revival resumes after turn reset");
    }

    private static void OpponentTurn()
    {
        Start(Gazelle);
        _duel.Player = 1;
        ClientCard gazelle = _bot.Hand[0];
        ClientCard wing = _bot.MonsterZone[0] = Card(Wing, CardLocation.MonsterZone);
        ClientCard king = _bot.MonsterZone[1] = Card(King, CardLocation.MonsterZone);
        ClientCard fusion = _bot.SpellZone[0] = Card(Fusion, CardLocation.SpellZone);
        ClientCard target = _duel.Fields[1].MonsterZone[0] = Card(Apprentice, CardLocation.MonsterZone, 1);
        _duel.Fields[1].SpellZone[0] = Card(0, CardLocation.SpellZone, 1);
        Check(Accept(fusion), "opponent board enables Guardian");
        Chain(fusion);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(King, CardLocation.Extra), Card(Guardian, CardLocation.Extra)).Id == Guardian,
            "Guardian when two opposing cards exist");
        var picked = _ai.OnSelectCard(new[] { king, wing, gazelle }, 3, 3, HintMsg.FusionMaterial, false);
        Check(picked.Count == 3 && picked.Contains(king) && picked.Contains(wing) && picked.Contains(gazelle),
            "Guardian uses two on field plus one in hand");
        End();
        _bot.MonsterZone[1] = null;
        ClientCard kingGy = Card(King, CardLocation.Grave);
        _bot.Graveyard.Add(kingGy);
        Check(!Accept(kingGy, 1), "King waits for the Abyss send");
        Chain(fusion);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(King, CardLocation.Extra), Card(Berfomet, CardLocation.Extra)).Id == Berfomet,
            "opponent turn Berfomet precedes Abyss");
        End();
        Chain(Card(Berfomet, CardLocation.MonsterZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.ToGrave, Card(Tao), Card(Abyss)).Id == Abyss, "Berfomet sends Abyss");
        End();
        ClientCard statue = Card(Abyss, CardLocation.Grave);
        _bot.Graveyard.Add(statue);
        Check(Accept(kingGy, 1), "King accepts once Abyss is in the graveyard");
        Chain(kingGy, 1);
        Check(Pick(HintMsg.SpSummon, Card(Wing, CardLocation.Grave), statue) == statue, "King revives Abyss");
        End();
        ClientCard lars = Card(Lars, CardLocation.MonsterZone);
        Chain(target);
        Check(Accept(lars), "Lars answers live face-up source");
        Chain(lars);
        Check(Pick(HintMsg.Disable, Card(King, CardLocation.MonsterZone, 1), target) == target, "Lars targets the actual source");
        End();
        Chain(Card(MaxxC, CardLocation.Hand, 1));
        Check(!Accept(lars), "Lars declines unrelated hand effect");
        Check(!Accept(Card(Mirror, CardLocation.Grave), 1), "Mirror declines a hand activation");
        End();
        Chain(target);
        _duel.ChainTargets.Add(wing);
        Check(Accept(Card(Mirror, CardLocation.Grave), 1), "Mirror responds to an opposing field monster");
        Check(Accept(Card(Coatl, CardLocation.Grave), 1), "Coatl answers a targeting effect");
        End();
        ClientCard banished = Card(Mirror, CardLocation.Removed);
        Chain(Card(Berfomet, CardLocation.Grave), 1);
        Check(Pick(HintMsg.SpSummon, Card(Gazelle, CardLocation.Removed), banished) == banished,
            "Berfomet recovers banished Mirror");
    }

    private static void Bosses()
    {
        Start(Fusion, Imp);
        _duel.Player = 1;
        _bot.MonsterZone[0] = Card(King, CardLocation.MonsterZone);
        ClientCard enemy = _duel.Fields[1].MonsterZone[0] = Card(Apprentice, CardLocation.MonsterZone, 1);
        ClientCard fusion = Card(Fusion, CardLocation.SpellZone);
        Check(Accept(fusion), "spare DARK and King allow Dragostapelia");
        Chain(fusion);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(King, CardLocation.Extra), Card(Dragostapelia, CardLocation.Extra)).Id == Dragostapelia,
            "Dragostapelia when Guardian lacks materials");
        End();
        Chain(enemy);
        ClientCard drago = Card(Dragostapelia, CardLocation.MonsterZone);
        Check(Accept(drago), "Dragostapelia responds to an on-field effect");
        Chain(drago);
        Check(Pick(HintMsg.Faceup, Card(King, CardLocation.MonsterZone, 1), enemy) == enemy, "counter targets the active monster");
        End();
        Start(Poly, Coatl, Mirror, Apprentice);
        _duel.Turn = 3;
        ClientCard king = _bot.MonsterZone[0] = Card(King, CardLocation.MonsterZone);
        typeof(ClientCard).GetProperty("Alias").SetValue(king, FlyingBeast);
        _duel.Fields[1].MonsterZone[0] = Card(Imp, CardLocation.MonsterZone, 1);
        Chain(_bot.Hand[0]);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Guardian, CardLocation.Extra), Card(IllusionBeast, CardLocation.Extra)).Id == IllusionBeast,
            "current Flying Beast name unlocks the multi-attack Fusion");
        Check(_ai.OnSelectCard(_bot.Hand.Skip(1).Concat(new[] { king }).ToList(), 2, 4, HintMsg.FusionMaterial, false).Count == 4,
            "Illusion Beast takes extra Illusions for repeat attacks");
        Check(_ai.OnSelectCard(new[] { Card(Coatl, CardLocation.Hand) }, 0, 1, HintMsg.FusionMaterial, true).Count == 0,
            "finishes the optional Fusion subgroup when complete");
        End();
        ClientCard beast = Card(IllusionBeast, CardLocation.MonsterZone);
        Check(_ai.Executor.OnSelectAttacker(new[] { king, beast }, new[] { enemy }) == beast && Accept(beast),
            "Illusion Beast attacks first and takes its ATK reduction trigger");
        Start(Poly, Mirror, Coatl, Fusion);
        _bot.MonsterZone[0] = Card(Apprentice, CardLocation.MonsterZone);
        _duel.Fields[1].MonsterZone[0] = enemy;
        Check(!Accept(_bot.Hand[3]) && Accept(_bot.Hand[0]),
            "Guardian needs a Beast or Fiend only when using Chimera Fusion");
        Chain(Card(Guardian, CardLocation.MonsterZone));
        _duel.SolvingChainIndex = 1;
        ClientCard hidden = Card(0, CardLocation.SpellZone, 1);
        hidden.Position = (int)CardPosition.FaceDownDefence;
        Check(Pick(HintMsg.Destroy, hidden, enemy) == enemy, "Guardian ranks public monster above unknown set");
    }

    private static void Staples()
    {
        Start(Gazelle);
        _duel.Fields[1].SpellZone[0] = Card(0, CardLocation.SpellZone, 1);
        _duel.Fields[1].SpellZone[0].Position = (int)CardPosition.FaceDownDefence;
        Check(Accept(Card(Duster, CardLocation.Hand)), "Duster clears a single unknown back row before Gazelle");
        _duel.Player = 1;
        Check(Accept(Card(MaxxC, CardLocation.Hand)), "Maxx C on opponent turn");
        ClientCard active = _duel.Fields[1].MonsterZone[0] = Card(Gazelle, CardLocation.MonsterZone, 1);
        Chain(active);
        Check(Accept(Card(Ash, CardLocation.Hand)), "Ash responds to an opposing search");
        Check(Accept(Card(Imperm, CardLocation.SpellZone))
            && Pick(HintMsg.Disable, Card(Imp, CardLocation.MonsterZone, 1), active) == active, "Impermanence targets source");
        End();
        _duel.Player = 0;
        Chain(Card(Ash, CardLocation.Grave, 1));
        Check(Accept(Card(Called, CardLocation.Hand))
            && Pick(HintMsg.Remove, Card(Imp, CardLocation.Grave, 1), _duel.CurrentChain[0]).Id == Ash,
            "Called by the Grave protects searches against Ash");
        End();
        Chain(Card(Patchwork, CardLocation.SpellZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Poly), Card(Poly)).Id == Poly
            && Pick(HintMsg.AddToHand, Card(Imp), Card(Imp)).Id == Imp, "Patchwork handles both separate searches");
        End();
        Chain(Card(Imp, CardLocation.Grave));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Patchwork), Card(Patchwork)).Id == Patchwork, "Imp replaces itself with Patchwork");
    }

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        DecksManager.Init();
        _deck = Deck.Load(Path.GetFullPath(args[1]));
        Check(_deck.Cards.Count == 40 && _deck.ExtraCards.Count == 15, "40 Main and 15 Extra");
        var supported = new HashSet<int> { Mirror, Wing, Coatl, Gazelle, Fusion, Poly, Patchwork, Imp,
            King, Berfomet, Guardian, Apprentice, Tao, Abyss, Lars, MaxxC, Dragostapelia, IllusionBeast,
            Ash, Called, Imperm, Duster };
        Check(supported.SetEquals(_deck.Cards.Concat(_deck.ExtraCards).Select(c => Card(c.Id).Id)), "all 22 card identities match the model");
        MirrorLine();
        StarterAndRecovery();
        PureAndPatchwork();
        Interruptions();
        OpponentTurn();
        Bosses();
        Staples();
        Console.WriteLine("{0} synthetic Chimera checks passed.", _checks);
    }
}
