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
    private const int Colossus = 15291624, RaiOh = 71564252, Jowgen = 41855169, VanityRuler = 72634965;
    private const int Chixiao = 69248256, Taia = 56495147, Monk = 32519092, Vishuda = 23431858;
    private const int Baxia = 83755611, MoYe = 20001443;
    private const int Draco = 5041348, Chengying = 96633955;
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
        ChainDescription(card, card.Id * 16 + offset);
    }

    private static void ChainDescription(ClientCard card, int description)
    {
        _duel.LastChainLocation = card.Location;
        _ai.OnChaining(card, card.Controller);
        _duel.ChainTargetOnly.Clear();
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, description));
        _duel.LastChainPlayer = card.Controller;
    }

    private static void End()
    {
        _ai.OnChainEnd();
        _duel.SolvingChainIndex = 0;
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.ChainTargets.Clear();
        _duel.LastChainTargets.Clear();
        _duel.ChainTargetOnly.Clear();
        _duel.LastChainLocation = 0;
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
        var enemyAsh = Card(Ash, CardLocation.Grave, 1);
        _duel.Fields[1].Graveyard.Add(enemyAsh);
        ChainDescription(enemyAsh, 0);
        Check(Accept(Card(Called, CardLocation.Hand))
            && Pick(HintMsg.Remove, Card(Imp, CardLocation.Grave, 1), enemyAsh) == enemyAsh,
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

    private static void Fresh(params int[] hand)
    {
        Start(hand);
        _bot.LifePoints = _duel.Fields[1].LifePoints = 8000;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        foreach (var card in _bot.Hand)
            card.Position = (int)CardPosition.FaceDownDefence;
    }

    private static ClientCard Deploy(int id, int slot, bool normal = false, ClientCard selected = null)
    {
        var card = selected ?? _bot.Hand.FirstOrDefault(c => c.Id == id) ?? _bot.ExtraDeck.First(c => c.Id == id);
        var origin = card.Location;
        if (origin == CardLocation.Deck) RemoveMain(card);
        _bot.Hand.Remove(card);
        _bot.ExtraDeck.Remove(card);
        card.Sequence = slot;
        card.LastLocation = origin;
        card.Location = CardLocation.MonsterZone;
        card.Position = (int)CardPosition.FaceUpAttack;
        foreach (string field in new[] { "Type", "Level", "Attack", "Defense", "Race", "Attribute" })
            typeof(ClientCard).GetProperty(field).SetValue(card, typeof(NamedCard).GetProperty(field).GetValue(card.Data));
        if (id == King || id == Berfomet || id == IllusionBeast)
            typeof(ClientCard).GetProperty("Alias").SetValue(card, FlyingBeast);
        _bot.MonsterZone[slot] = card;
        _ai.OnMove(card, 0, (int)origin, 0, (int)CardLocation.MonsterZone);
        _duel.LastSummonedCards.Clear();
        if (!normal) _ai.CleanSelectMaterials();
        _duel.SummoningCards.Add(card);
        _duel.LastSummonPlayer = 0;
        if (normal) _ai.OnSummoning();
        else _ai.OnSpSummoning();
        _duel.LastSummonedCards.Add(card);
        if (!normal)
        {
            card.IsSpecialSummoned = true;
            _ai.OnSpSummoned();
        }
        _duel.SummoningCards.Clear();
        return card;
    }

    private static void Send(ClientCard card)
    {
        var origin = card.Location;
        if (origin == CardLocation.Hand) _bot.Hand.Remove(card);
        if (origin == CardLocation.MonsterZone) _bot.MonsterZone[card.Sequence] = null;
        if (origin == CardLocation.SpellZone) _bot.SpellZone[card.Sequence] = null;
        card.LastLocation = origin;
        card.Location = CardLocation.Grave;
        card.Position = (int)CardPosition.FaceUpAttack;
        _bot.Graveyard.Add(card);
        _ai.OnMove(card, 0, (int)origin, 0, (int)CardLocation.Grave);
    }

    private static void Resolve(bool negated)
    {
        int index = _duel.CurrentChain.Count;
        _duel.SolvingChainIndex = index;
        if (negated) _duel.NegatedChainIndexList.Add(index);
        _ai.OnChainSolved(index);
        End();
    }

    private static bool Restriction(string field)
    {
        var flag = typeof(ChimeraExecutor).GetField(field,
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Check(flag != null && flag.FieldType == typeof(bool), "Find the " + field + " resolution flag");
        return (bool)flag.GetValue(_ai.Executor);
    }

    private static void ResolutionLocks()
    {
        foreach (bool negated in new[] { true, false })
        {
            Fresh(Wing, Tao);
            var wing = Deploy(Wing, 1);
            Chain(wing);
            Check(!Restriction("_fusionOnly"), "Wing has no restriction before resolution");
            Resolve(negated);
            Check(Restriction("_fusionOnly") != negated, "Wing Extra Deck lock follows resolved field effect");
            var tao = _bot.Hand.Single();
            Send(tao);
            Chain(tao);
            Resolve(negated);
            Check(Restriction("_graveIllusions") != negated, "Tao grave revival lock follows resolution");
            _duel.Turn++;
            _ai.OnNewTurn();
            Check(!Restriction("_fusionOnly") && !Restriction("_graveIllusions"), "Both summon locks expire next turn");
        }
        Fresh(Wing, Mirror);
        var material = Deploy(Wing, 0);
        Send(_bot.Hand.Single());
        Send(material);
        Chain(material, 1);
        Resolve(false);
        Check(!Restriction("_fusionOnly"), "Wing revival does not impose its search restriction");
    }

    private static void LarsAfterStoppedWing()
    {
        Fresh(Wing, Apprentice);
        var wing = Deploy(Wing, 1);
        Chain(wing);
        Resolve(true);
        var apprentice = Deploy(Apprentice, 2);
        var king = Deploy(King, 3);
        foreach (var spent in _bot.ExtraDeck.Where(c => c.Id == Berfomet).ToArray())
            _bot.ExtraDeck.Remove(spent);
        var menu = new MainPhase { CanEndPhase = true };
        menu.SpecialSummonableCards.Add(_bot.ExtraDeck.First(c => c.Id == Lars));
        _duel.MainPhase = menu;
        Check(_ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.SpSummon,
            "Negated Wing search leaves the real Apprentice and King Rank 6 line legal");
        var selected = _ai.OnSelectCard(new[] { king, apprentice }, 2, 2, HintMsg.XyzMaterial, false);
        Check(selected.Count == 2 && selected.Contains(king) && selected.Contains(apprentice),
            "Use the two actually offered Level 6 monsters");
    }

    private static void ApprenticeCost()
    {
        Fresh(Apprentice, Imp, MaxxC, Ash, Imperm);
        var apprentice = _bot.Hand[0];
        var imp = _bot.Hand[1];
        var menu = new MainPhase { CanEndPhase = true };
        menu.SpecialSummonableCards.Add(apprentice);
        _duel.MainPhase = menu;
        Check(_ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.SpSummon,
            "Start Apprentice from an actual idle menu");
        var offered = _bot.Hand.Skip(1).Reverse().ToArray();
        Check(_duel.CurrentChain.Count == 0 && Pick(HintMsg.Discard, offered) == imp,
            "Pay Imp outside a chain for the Apprentice summon procedure");
        Send(imp);
        Deploy(Apprentice, 2);
        Chain(imp);
        Resolve(true);
        Check(_bot.Graveyard.Contains(imp) && !_bot.Hand.Any(c => c.Id == Patchwork),
            "Interrupted Imp search cannot refund its discard");
        Check(Restriction("_procedure"), "The Apprentice summon procedure stays spent after a stopped search");
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(!Restriction("_procedure"), "The Apprentice summon procedure resets on a fresh turn");
    }

    private static void MirrorDodge()
    {
        Fresh(Mirror, Gazelle, Fusion);
        var mirror = Deploy(Mirror, 2, true);
        var hostile = Card(Imperm, CardLocation.SpellZone, 1);
        _duel.Fields[1].SpellZone[0] = hostile;
        Chain(hostile);
        _duel.ChainTargets.Add(mirror);
        _duel.CurrentChainInfo.Last().Targets.Add(mirror);
        var replies = new[] { _bot.Hand.Single(c => c.Id == Fusion), mirror };
        int choice = _ai.OnSelectChain(replies, new[] { Fusion * 16, Mirror * 16 }, new[] { false, false });
        Check(choice == 1, "Tribute targeted Mirror before consuming a held Fusion");
        Send(mirror);
        Chain(mirror);
        Resolve(true);
        Check(_bot.Graveyard.Contains(mirror) && _bot.Hand.Contains(replies[0]),
            "A stopped Mirror tribute stays paid without spending the held Fusion");
    }

    private static void CoatlMove()
    {
        Fresh(Coatl, Coatl, Gazelle);
        var coatl = _bot.Hand[0];
        var duplicate = _bot.Hand[1];
        Check(Accept(coatl), "Use Coatl as the first search");
        Send(coatl);
        Chain(coatl);
        Resolve(true);
        Check(Restriction("_coatlDiscarded"), "A negated Coatl search keeps the discard spent after movement");
        _duel.Turn += 2;
        _ai.OnNewTurn();
        Check(!Restriction("_coatlDiscarded") && Accept(duplicate), "A second Coatl may search on a fresh own turn");
    }

    private static void DrawPressure()
    {
        foreach (int tax in new[] { MaxxC, 42141493 })
        {
            Fresh(Wing, Mirror);
            Chain(Card(tax, CardLocation.Hand, 1));
            Resolve(false);
            var wing = Deploy(Wing, 0);
            Send(_bot.Hand.Single());
            Send(wing);
            Deploy(King, 2);
            Check(Accept(wing, 1) == (tax == 42141493), "Compare Wing revival under draw effect " + tax);
        }
    }

    private static void GuardianSplit(int count)
    {
        Fresh(Wing, Gazelle, Imp, Fusion);
        _duel.Turn = 2;
        _duel.Player = 1;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var king = Deploy(King, 0);
        var wing = Deploy(Wing, 1);
        var fusion = _bot.Hand.Single(c => c.Id == Fusion);
        _bot.Hand.Remove(fusion);
        fusion.Location = CardLocation.SpellZone;
        _bot.SpellZone[0] = fusion;
        var enemy = _duel.Fields[1];
        var first = enemy.MonsterZone[0] = Card(Apprentice, CardLocation.MonsterZone, 1);
        var hidden = Card(0, CardLocation.SpellZone, 1);
        hidden.Position = (int)CardPosition.FaceDownDefence;
        if (count == 2) enemy.SpellZone[0] = hidden;
        var transient = enemy.SpellZone[1] = Card(Imperm, CardLocation.SpellZone, 1);
        Chain(transient);
        _duel.ChainTargets.Add(king);
        _duel.CurrentChainInfo.Last().Targets.Add(king);
        Check(_ai.OnSelectChain(new[] { fusion }, new[] { Fusion * 16 }, new[] { false }) == 0,
            "Use set Fusion against targeted removal with " + count + " permanent targets");
        Chain(fusion);
        _duel.SolvingChainIndex = 2;
        Check(Pick(HintMsg.SpSummon, Card(King, CardLocation.Extra), Card(Guardian, CardLocation.Extra)).Id == Guardian,
            "Choose Guardian with enough surviving destruction targets");
        var materials = new[] { king, wing }.Concat(_bot.Hand).ToArray();
        var chosen = _ai.OnSelectCard(materials, 3, 3, HintMsg.FusionMaterial, false);
        Check(chosen.Count == 3 && chosen.Distinct().Count() == 3 && chosen.All(materials.Contains) &&
            chosen.Count(c => c.Location == CardLocation.MonsterZone) == count,
            "Match the field material count to surviving permanents, excluding the resolving trap");
        End();
        foreach (var card in chosen) Send(card);
        Send(fusion);
        enemy.SpellZone[1] = null;
        var guardian = Deploy(Guardian, 3);
        Chain(guardian);
        _duel.SolvingChainIndex = 1;
        var targets = count == 2 ? new[] { hidden, first } : new[] { first };
        var destroyed = _ai.OnSelectCard(targets, count, count, HintMsg.Destroy, false);
        Check(destroyed.Count == count && targets.All(destroyed.Contains), "Destroy exactly " + count + " actual offers");
    }

    private static void GuardianOne() { GuardianSplit(1); }
    private static void GuardianTwo() { GuardianSplit(2); }
    private static void RepeatBattle(bool negated)
    {
        Fresh(Poly, Mirror, Coatl);
        _duel.Turn = 3;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var king = Deploy(King, 2);
        var target = _duel.Fields[1].MonsterZone[0] = Card(91188343, CardLocation.MonsterZone, 1);
        var spell = _bot.Hand[0];
        Chain(spell);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(IllusionBeast, CardLocation.Extra)).Id == IllusionBeast,
            "Take the actual Illusion Beast offer");
        var offers = new[] { king, _bot.Hand[1], _bot.Hand[2] };
        var materials = _ai.OnSelectCard(offers, 2, 3, HintMsg.FusionMaterial, false);
        Check(materials.Count == 3 && offers.All(materials.Contains), "Use three actual materials for three monster attacks");
        foreach (var card in materials) Send(card);
        Send(spell);
        var beast = Deploy(IllusionBeast, 1);
        Resolve(false);
        for (int attempt = 0; attempt < 3; attempt++)
        {
            _duel.Phase = DuelPhase.BattleStep;
            _ai.OnNewPhase();
            var menu = new BattlePhase { CanEndPhase = true, CanMainPhaseTwo = true };
            menu.AttackableCards.Add(beast);
            var reply = _ai.OnSelectBattleCmd(menu);
            Check(reply.Action == BattlePhaseAction.BattleAction.Attack &&
                Pick(HintMsg.AttackTarget, target) == target, "Use a fresh legal attack offer against Earth " + (attempt + 1));
            _bot.BattlingMonster = beast;
            _duel.Fields[1].BattlingMonster = target;
            _duel.Phase = DuelPhase.Damage;
            _ai.OnNewPhase();
            if (attempt == 0)
            {
                Check(Accept(beast), "Take the damage-step reduction on the current opponent");
                Chain(beast);
                Resolve(negated);
                if (!negated)
                {
                    typeof(ClientCard).GetProperty("Attack").SetValue(target, 0);
                    typeof(ClientCard).GetProperty("Disabled").SetValue(target, 1);
                }
            }
            beast.Attacked = true;
            _bot.BattlingMonster = _duel.Fields[1].BattlingMonster = null;
        }
        Check(target.Attack == (negated ? 1000 : 0), "Read the actual ATK after the reduction resolves or is negated");
        _duel.Phase = DuelPhase.BattleStep;
        _ai.OnNewPhase();
        var finalMenu = new BattlePhase { CanEndPhase = true, CanMainPhaseTwo = true };
        Check(_ai.OnSelectBattleCmd(finalMenu).Action != BattlePhaseAction.BattleAction.Attack,
            "Never infer an extra attack after the legal offers end");
    }

    private static void IllusionAttacks() { RepeatBattle(false); }
    private static void NegatedReduction() { RepeatBattle(true); }

    private static MainPhase ProbeMenu()
    {
        var menu = new MainPhase { CanEndPhase = true };
        _duel.MainPhase = menu;
        return menu;
    }

    private static void Offer(MainPhase menu, ClientCard card, int description)
    {
        menu.ActivableIndexes.Add(menu.ActivableCards.Count);
        menu.ActivableCards.Add(card);
        menu.ActivableDescs.Add(description);
    }

    private static void DuplicateIllusions()
    {
        Fresh(Mirror, Mirror, Fusion);
        _duel.Turn = 3;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var king = Deploy(King, 2);
        _duel.Fields[1].MonsterZone[0] = Card(91188343, CardLocation.MonsterZone, 1);
        var spell = _bot.Hand.Single(c => c.Id == Fusion);
        var menu = ProbeMenu();
        menu.CanBattlePhase = true;
        Offer(menu, spell, Fusion * 16);
        Check(_ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
            "See lethal through Earth with King and two physical copies of Mirror");
        _bot.Hand.Remove(spell);
        spell.Location = CardLocation.SpellZone;
        _bot.SpellZone[0] = spell;
        _ai.OnMove(spell, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
        Chain(spell);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Berfomet, CardLocation.Extra),
            Card(IllusionBeast, CardLocation.Extra)).Id == IllusionBeast,
            "Prioritize the repeat attacker over the Berfomet alternative");
        var offers = new[] { king, _bot.Hand[0], _bot.Hand[1] };
        var chosen = _ai.OnSelectCard(offers, 2, 3, HintMsg.FusionMaterial, false);
        Check(chosen.Count == 3 && offers.All(chosen.Contains),
            "Count both physical Mirror copies as separate Illusion materials");
    }

    private static void PatchworkBeforeApprentice()
    {
        Fresh(Gazelle, Imp, Imperm, Ash, Patchwork, MaxxC, Apprentice, Fusion);
        var gazelle = Deploy(Gazelle, 2, true);
        Chain(gazelle);
        Resolve(false);
        var imp = _bot.Hand.First(c => c.Id == Imp);
        Send(imp);
        Send(gazelle);
        var king = Deploy(King, 2);
        Chain(king);
        Resolve(false);
        Chain(imp);
        Resolve(false);
        var trap = _bot.Hand[0];
        var patch = _bot.Hand[2];
        var apprentice = _bot.Hand[4];
        var fusion = _bot.Hand[5];
        var menu = ProbeMenu();
        menu.SpecialSummonableCards.Add(apprentice);
        menu.SpellSetableCards.Add(trap);
        menu.SpellSetableCards.Add(patch);
        menu.SpellSetableCards.Add(fusion);
        Offer(menu, _bot.Hand[3], MaxxC * 16);
        Offer(menu, patch, 0);
        Offer(menu, fusion, Fusion * 16);
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index] == patch,
            "Use Patchwork before committing the Apprentice discard when a second Imp remains");
    }

    private static MainPhase WeakMenu()
    {
        var menu = ProbeMenu();
        foreach (var card in _bot.Hand.Where(c => c.Id == Ash || c.Id == Imp || c.Id == MaxxC))
        {
            card.ActionIndex[(int)MainPhaseAction.MainAction.Summon] = menu.SummonableCards.Count;
            menu.SummonableCards.Add(card);
            card.ActionIndex[(int)MainPhaseAction.MainAction.SetMonster] = menu.MonsterSetableCards.Count;
            menu.MonsterSetableCards.Add(card);
        }
        return menu;
    }

    private static MainPhaseAction GuardianAction(MainPhase menu, bool timeout)
    {
        if (!timeout) return _ai.OnSelectIdleCmd(menu);
        var gate = (System.Threading.SemaphoreSlim)typeof(ChimeraExecutor).GetField("Capacity",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        gate.Wait();
        gate.Wait();
        try
        {
            return _ai.OnSelectIdleCmd(menu);
        }
        finally
        {
            gate.Release(2);
        }
    }

    private static void ChainRecovery()
    {
        foreach (string state in new[] { "Poly", "quick", "negated", "timeout", "duplicate", "no extra", "no spell", "Dyna", "disabled" })
        {
            int spellId = state == "quick" ? Fusion : Poly;
            Fresh(Ash, Imp, state == "duplicate" ? Ash : MaxxC, state == "no spell" ? Called : spellId);
            _duel.Turn = 3;
            var target = _duel.Fields[1].MonsterZone[0] = Card(state == "Dyna" || state == "disabled"
                ? ChimeraExecutor.CardId.Dyna : 47710198, CardLocation.MonsterZone, 1);
            if (state == "disabled")
                typeof(ClientCard).GetProperty("Disabled").SetValue(target, 1, null);
            if (state == "no extra")
                foreach (var card in _bot.ExtraDeck.Where(c => c.Id == Guardian).ToList()) _bot.ExtraDeck.Remove(card);
            var menu = WeakMenu();
            var action = GuardianAction(menu, state == "timeout");
            if (state == "no spell")
            {
                Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == Imp,
                    "Retain the ordinary Chain normal without a Fusion spell");
                continue;
            }
            if (state == "Dyna" || state == "no extra" || state == "duplicate")
            {
                Check(action.Action != MainPhaseAction.MainAction.Summon, "No Guardian setup with " + state);
                continue;
            }
            Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == Imp,
                "Use the offered Chain as the Guardian field material with " + state);
            var body = Deploy(Imp, 1, true);
            var spell = _bot.Hand.Single(c => c.Id == spellId);
            menu = ProbeMenu();
            Offer(menu, spell, spellId == Fusion ? Fusion * 16 : 0);
            Check(_ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
                "Replan with the actual Fusion offer after the normal");
            Chain(spell);
            if (state == "negated")
            {
                Resolve(true);
                Check(_bot.MonsterZone[1] == body && _bot.Hand.Any(c => c.Id == Ash) && _bot.Hand.Any(c => c.Id == MaxxC),
                    "A stopped spell keeps both hand materials and Chain");
                continue;
            }
            _duel.SolvingChainIndex = 1;
            var guard = _bot.ExtraDeck.First(c => c.Id == Guardian);
            Check(Pick(HintMsg.SpSummon, guard) == guard, "Choose the offered Guardian");
            var cards = new[] { _bot.Hand.First(c => c.Id == Ash), body, _bot.Hand.First(c => c.Id == MaxxC) };
            var chosen = _ai.OnSelectCard(cards, 3, 3, HintMsg.FusionMaterial, false);
            Check(chosen.Count == 3 && cards.All(chosen.Contains), "One field and two distinct hand materials");
            Resolve(false);
        }
    }

    private static void GuardianWithWing(int spellId)
    {
        foreach (string state in new[] { "duplicate", "no extra", "Dyna", "no spell", "normal", "reordered",
            "negated", "timeout", "Droll", "Tao" })
        {
            int third = state == "Tao" ? Tao : Wing;
            int second = state == "duplicate" ? Ash : MaxxC;
            int spell = state == "no spell" ? Duster : spellId;
            bool reverse = state == "reordered";
            if (reverse) Fresh(Called, Called, spell, third, second, Ash);
            else Fresh(Ash, second, third, spell, Called, Called);
            _duel.Turn = 2;
            var enemy = _duel.Fields[1].MonsterZone[0] = Card(state == "Dyna" ? ChimeraExecutor.CardId.Dyna : 89631139,
                CardLocation.MonsterZone, 1);
            if (state == "no extra")
                foreach (var card in _bot.ExtraDeck.Where(c => c.Id == Guardian).ToList()) _bot.ExtraDeck.Remove(card);
            if (state == "Droll")
            {
                Chain(Card(Droll, CardLocation.Hand, 1));
                Resolve(false);
            }

            var menu = StarterMenu(false);
            var action = GuardianAction(menu, state == "timeout");
            if (state == "duplicate" || state == "no extra" || state == "Dyna" || state == "no spell" ||
                state == "Droll" || third == Tao && spellId == Fusion)
            {
                Check(action.Action != MainPhaseAction.MainAction.Summon,
                    "Conserve the hand traps without a live Guardian line under " + state);
                if (state != "Droll") continue;
                _duel.Turn += 2;
                _ai.OnNewTurn();
                _ai.OnNewPhase();
                menu = StarterMenu(false);
                action = _ai.OnSelectIdleCmd(menu);
            }
            var fusion = _bot.Hand.Single(c => c.Id == spellId);
            Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == MaxxC,
                "Normal Summon Maxx C and keep Ash in hand for " + fusion.Name + " with " + state);
            var body = Deploy(MaxxC, 1, true);
            var ash = _bot.Hand.Single(c => c.Id == Ash);
            var other = _bot.Hand.Single(c => c.Id == third);
            menu = ProbeMenu();
            Offer(menu, fusion, spellId == Fusion ? Fusion * 16 : 0);
            action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index] == fusion,
                "Use the newly offered spell after placing a field material");
            PlayFromHand(fusion);
            Chain(fusion);
            if (state == "negated")
            {
                Resolve(true);
                Send(fusion);
                Check(_bot.MonsterZone[1] == body && _bot.Hand.Contains(ash) && _bot.Hand.Contains(other) &&
                    !_ai.HaveSelectedCards(), "A negated Fusion spends no materials and leaves no selection");
                continue;
            }
            var guardian = MakeGuardian(fusion, body, ash, other, reverse);
            Check(Accept(guardian), "Take the Guardian draw and destruction trigger with " + enemy.Name + " present");
        }
    }

    private static ClientCard MakeGuardian(ClientCard fusion, ClientCard body, ClientCard ash, ClientCard other, bool reverse)
    {
        _duel.SolvingChainIndex = 1;
        var guardian = _bot.ExtraDeck.First(c => c.Id == Guardian);
        Check(Pick(HintMsg.SpSummon, guardian) == guardian, "Take the offered Guardian Chimera");
        var remaining = new List<ClientCard> { ash, body, other };
        if (reverse) remaining.Reverse();
        while (remaining.Count > 0)
        {
            var material = Pick(HintMsg.FusionMaterial, remaining.ToArray());
            Check(remaining.Remove(material), "Use each offered Guardian material once including " + material.Name);
        }
        Send(ash);
        Send(body);
        Send(other);
        Deploy(Guardian, 1);
        Resolve(false);
        Send(fusion);
        return guardian;
    }

    private static void GuardianPoly() { GuardianWithWing(Poly); }
    private static void GuardianQuick() { GuardianWithWing(Fusion); }

    private static void StrandedDefense()
    {
        foreach (string state in new[] { "lethal", "replace", "Ash", "Maxx", "hold", "one short", "defense", "covered" })
        {
            int blocker = state == "Ash" || state == "one short" || state == "defense" || state == "covered" ? Ash :
                state == "Maxx" || state == "hold" ? MaxxC : Imp;
            Fresh(Poly, blocker);
            _duel.Turn = 3;
            _bot.LifePoints = state == "replace" || state == "hold" ? 8000 : state == "one short" ? 2901 : 2900;
            var target = _duel.Fields[1].MonsterZone[0] = Card(47710198, CardLocation.MonsterZone, 1);
            if (state == "defense") target.Position = (int)CardPosition.FaceUpDefence;
            if (state == "covered") Deploy(Berfomet, 3);
            var menu = WeakMenu();
            var action = _ai.OnSelectIdleCmd(menu);
            bool set = state == "lethal" || state == "replace" || state == "Ash" || state == "Maxx";
            Check(set ? action.Action == MainPhaseAction.MainAction.SetMonster && menu.MonsterSetableCards[action.Index].Id == blocker :
                action.Action == MainPhaseAction.MainAction.ToEndPhase, "Block or conserve the stranded hand with " + state);
        }
    }

    private static void ClearSingleLock()
    {
        foreach (string state in new[] { "Apprentice", "Gazelle", "Mirror", "Rai-Oh", "negated", "disabled",
            "Droll", "two", "no starter", "no payment", "no offer" })
        {
            int id = state == "Gazelle" || state == "Rai-Oh" ? Gazelle : state == "Mirror" ? Mirror : Apprentice;
            if (state == "no payment") Fresh(Imperm, Apprentice);
            else if (state == "no starter") Fresh(Imperm, Ash);
            else Fresh(Imperm, id, Wing, Called);
            _duel.Turn = 2;
            var target = _duel.Fields[1].MonsterZone[0] = Card(state == "Rai-Oh" ? RaiOh : Colossus, CardLocation.MonsterZone, 1);
            var decoy = _duel.Fields[1].MonsterZone[1] = Card(state == "two" ? Colossus : Imp, CardLocation.MonsterZone, 1);
            decoy.Sequence = 1;
            if (state == "disabled")
                typeof(ClientCard).GetProperty("Disabled").SetValue(target, 1, null);
            if (state == "Droll")
            {
                Chain(Card(Droll, CardLocation.Hand, 1));
                Resolve(false);
            }
            var menu = ProbeMenu();
            var trap = _bot.Hand[0];
            if (state != "no starter")
            {
                if (id == Apprentice) menu.SpecialSummonableCards.Add(_bot.Hand[1]);
                else menu.SummonableCards.Add(_bot.Hand[1]);
            }
            if (state != "no offer") Offer(menu, trap, 0);
            menu.SpellSetableCards.Add(trap);
            var action = _ai.OnSelectIdleCmd(menu);
            bool clear = state == "Apprentice" || state == "Gazelle" || state == "Mirror" || state == "Rai-Oh" || state == "negated";
            Check((action.Action == MainPhaseAction.MainAction.Activate) == clear,
                "Preserve the hand trap window only for a live search under " + state);
            if (!clear) continue;
            Check(Pick(HintMsg.Disable, decoy, target) == target, "Target the single lock before a starter");
            _bot.Hand.Remove(trap);
            trap.Location = CardLocation.SpellZone;
            _bot.SpellZone[0] = trap;
            Chain(trap);
            Resolve(state == "negated");
            Send(trap);
            if (state != "negated")
                typeof(ClientCard).GetProperty("Disabled").SetValue(target, 1, null);
            menu = ProbeMenu();
            if (id == Apprentice) menu.SpecialSummonableCards.Add(_bot.Hand[0]);
            else menu.SummonableCards.Add(_bot.Hand[0]);
            action = _ai.OnSelectIdleCmd(menu);
            if (state == "negated")
                Check(!Accept(Card(Gazelle, CardLocation.MonsterZone)), "A stopped trap grants no Deck search");
            else
                Check(id == Apprentice ? action.Action == MainPhaseAction.MainAction.SpSummon :
                    action.Action == MainPhaseAction.MainAction.Summon, "Use the next real starter offer after the lock clears");
        }
    }

    private static void PlayFromHand(ClientCard card)
    {
        _bot.Hand.Remove(card);
        card.LastLocation = CardLocation.Hand;
        card.Location = CardLocation.SpellZone;
        card.Position = (int)CardPosition.FaceUpAttack;
        card.Sequence = 0;
        _bot.SpellZone[0] = card;
        _ai.OnMove(card, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
    }

    private static MainPhase StarterMenu(bool reverse)
    {
        var menu = ProbeMenu();
        menu.CanBattlePhase = true;
        foreach (var card in reverse ? _bot.Hand.Reverse() : _bot.Hand)
        {
            if (card.IsSpell() || card.IsTrap())
            {
                if (card.Id == Imperm || card.Id == Patchwork) Offer(menu, card, 0);
                card.ActionIndex[(int)MainPhaseAction.MainAction.SetSpell] = menu.SpellSetableCards.Count;
                menu.SpellSetableCards.Add(card);
            }
            else if (card.Id != Wing)
            {
                if (card.Id == MaxxC) Offer(menu, card, MaxxC * 16);
                card.ActionIndex[(int)MainPhaseAction.MainAction.Summon] = menu.SummonableCards.Count;
                menu.SummonableCards.Add(card);
                card.ActionIndex[(int)MainPhaseAction.MainAction.SetMonster] = menu.MonsterSetableCards.Count;
                menu.MonsterSetableCards.Add(card);
            }
        }
        return menu;
    }

    private static void SecondLock()
    {
        foreach (int id in new[] { ChimeraExecutor.CardId.Dyna, ChimeraExecutor.CardId.Kristya, Jowgen, VanityRuler,
            ChimeraExecutor.CardId.VanityFiend, ChimeraExecutor.CardId.VanityTrap })
        foreach (bool reverse in new[] { false, true })
        foreach (string state in new[] { "Gazelle", "disabled", "Mirror" })
        {
            Fresh(Imperm, Ash, state == "Gazelle" ? Gazelle : Mirror);
            _duel.Turn = 2;
            var enemy = _duel.Fields[1];
            var search = enemy.MonsterZone[0] = Card(id == ChimeraExecutor.CardId.Kristya ? RaiOh : Colossus, CardLocation.MonsterZone, 1);
            var second = id == ChimeraExecutor.CardId.VanityTrap
                ? (enemy.SpellZone[1] = Card(id, CardLocation.SpellZone, 1))
                : (enemy.MonsterZone[1] = Card(id, CardLocation.MonsterZone, 1));
            second.Sequence = 1;
            if (state == "disabled")
                typeof(ClientCard).GetProperty("Disabled").SetValue(second, 1, null);
            var menu = StarterMenu(reverse);
            var action = _ai.OnSelectIdleCmd(menu);
            bool clear = state != "Mirror";
            Check((action.Action == MainPhaseAction.MainAction.Activate) == clear,
                "Only spend Impermanence if the search survives " + second.Name + " with " + state);
            if (!clear) continue;
            var targets = enemy.GetFaceupMonsters().Where(c => !c.IsDisabled()).ToList();
            if (reverse) targets.Reverse();
            Check(Pick(HintMsg.Disable, targets.ToArray()) == search, "Clear " + search.Name + " for the available search");
        }
    }

    private static ClientCard ClearLock(MainPhase menu, ClientCard target, bool reverse, bool negated)
    {
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index].Id == Imperm,
            "Use Impermanence from the empty field against " + target.Name);
        var trap = menu.ActivableCards[action.Index];
        PlayFromHand(trap);
        var targets = _duel.Fields[1].GetFaceupMonsters().Where(c => !c.IsDisabled()).ToList();
        if (reverse) targets.Reverse();
        Check(Pick(HintMsg.Disable, targets.ToArray()) == target, "Target the blocking " + target.Name);
        Chain(trap);
        Resolve(negated);
        Send(trap);
        if (!negated) typeof(ClientCard).GetProperty("Disabled").SetValue(target, 1, null);
        return trap;
    }

    private static void UnlockMirror()
    {
        foreach (int id in new[] { ChimeraExecutor.CardId.Dyna, ChimeraExecutor.CardId.Kristya,
            ChimeraExecutor.CardId.VanityFiend, Jowgen, VanityRuler })
        foreach (bool reverse in new[] { false, true })
        foreach (bool negated in new[] { false, true })
        {
            if (negated) Fresh(Imperm, Ash, Mirror, Imperm);
            else Fresh(Imperm, Ash, Mirror);
            _duel.Turn = 2;
            var target = _duel.Fields[1].MonsterZone[0] = Card(id, CardLocation.MonsterZone, 1);
            var decoy = _duel.Fields[1].MonsterZone[1] = Card(Imp, CardLocation.MonsterZone, 1);
            decoy.Sequence = 1;
            var trap = ClearLock(StarterMenu(reverse), target, reverse, negated);
            var menu = StarterMenu(!reverse);
            var action = _ai.OnSelectIdleCmd(menu);
            if (negated)
            {
                Check(action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index] != trap
                    && _bot.Graveyard.Contains(trap) && Pick(HintMsg.Disable, decoy, target) == target,
                    "A negated trap leaves the lock active and the other copy available");
                continue;
            }
            Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == Mirror,
                "Normal Summon Mirror after the Special Summon lock clears");
            var mirror = Deploy(Mirror, 0, true);
            Check(Accept(mirror), "Tribute Mirror when the lock is disabled");
            Send(mirror);
            Chain(mirror);
            _duel.SolvingChainIndex = 1;
            var wing = Card(Wing);
            Check(Pick(HintMsg.SpSummon, reverse ? new[] { wing, Card(Gazelle) } : new[] { Card(Gazelle), wing }) == wing,
                "Take Big-Winged Berfomet from the offered Deck monsters");
            Resolve(false);
        }
    }

    private static void MirrorReset()
    {
        Fresh(Imperm, Mirror, Mirror);
        _duel.Turn = 2;
        var first = Deploy(Mirror, 0, true);
        Check(Accept(first), "Start the Mirror tribute before any opposing lock");
        Send(first);
        Chain(first);
        Resolve(true);
        Check(_bot.Graveyard.Contains(first) && _bot.GetMonsterCount() == 0,
            "A negated Mirror tribute stays paid without a Deck summon");
        _duel.Turn += 2;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var target = _duel.Fields[1].MonsterZone[0] = Card(ChimeraExecutor.CardId.Dyna, CardLocation.MonsterZone, 1);
        var menu = StarterMenu(false);
        Check(_ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate &&
            Pick(HintMsg.Disable, target) == target, "A fresh turn restores the other Mirror's starter window");
    }

    private static void UnlockCoatl()
    {
        foreach (int id in new[] { Colossus, RaiOh })
        foreach (string state in new[] { "two", "search", "negated", "Dyna" })
        {
            bool reverse = id == RaiOh;
            Fresh(Imperm, Ash, Coatl);
            _duel.Turn = 2;
            var coatl = _bot.Hand.Single(c => c.Id == Coatl);
            var target = _duel.Fields[1].MonsterZone[0] = Card(id, CardLocation.MonsterZone, 1);
            int other = state == "two" ? Colossus : state == "Dyna" ? ChimeraExecutor.CardId.Dyna : Imp;
            _duel.Fields[1].MonsterZone[1] = Card(other, CardLocation.MonsterZone, 1);
            _duel.Fields[1].MonsterZone[1].Sequence = 1;
            var menu = StarterMenu(reverse);
            if (state == "two")
            {
                Check(_ai.OnSelectIdleCmd(menu).Action != MainPhaseAction.MainAction.Activate,
                    "One trap cannot restore Coatl through two search locks");
                continue;
            }
            // Coatl cannot pay its discard while no Deck card can enter the hand.
            ClearLock(menu, target, reverse, false);
            menu = StarterMenu(!reverse);
            Offer(menu, coatl, Coatl * 16);
            var action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index] == coatl,
                "Use the newly offered Coatl search before committing the Normal Summon");
            Send(coatl);
            Chain(coatl);
            if (state == "negated")
            {
                Resolve(true);
                Check(_bot.Graveyard.Contains(coatl) && _bot.Hand.Single().Id == Ash && !_ai.HaveSelectedCards(),
                    "A stopped Coatl leaves the discard spent without a new starter");
                continue;
            }
            _duel.SolvingChainIndex = 1;
            var mirror = Card(Mirror);
            var gazelle = Card(Gazelle);
            var starter = state == "Dyna" ? gazelle : mirror;
            Check(Pick(HintMsg.AddToHand, reverse ? new[] { mirror, Card(Wing), gazelle } :
                new[] { gazelle, Card(Wing), mirror }) == starter, "Coatl finds " + starter.Name + " through " + target.Name);
            _bot.Deck.RemoveAt(_bot.Deck.Count - 1);
            _duel.AddCard(CardLocation.Hand, starter, 0, -1, (int)CardPosition.FaceDownDefence, starter.Id);
            var remaining = _deck.Cards.ToList();
            foreach (var seen in _bot.Hand.Concat(_bot.Graveyard))
                remaining.Remove(remaining.First(c => Card(c.Id).Id == seen.Id));
            _bot.SetInitialDeck(remaining);
            _ai.OnMove(starter, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
            Resolve(false);
            menu = StarterMenu(reverse);
            action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index] == starter,
                "Use the Normal Summon for the searched " + starter.Name);
            if (state != "Dyna") continue;
            Deploy(Gazelle, 0, true);
            Check(Accept(gazelle), "Gazelle searches on Normal Summon even with Dyna active");
            Chain(gazelle);
            _duel.SolvingChainIndex = 1;
            Check(Pick(HintMsg.AddToHand, Card(Wing), Card(Fusion)).Id == Fusion, "Keep Chimera Fusion under Dyna");
            Resolve(false);
        }
    }

    private static void UnlockGuardian()
    {
        foreach (int id in new[] { Imp, Wing })
        foreach (string state in new[] { "two", "search only", "resolve", "negated", "Colossus" })
        {
            bool reverse = id == Wing;
            Fresh(Imperm, id, MaxxC, Ash, Poly);
            _duel.Turn = 2;
            var enemy = _duel.Fields[1];
            var target = enemy.MonsterZone[0] = Card(state == "search only" ? Colossus : ChimeraExecutor.CardId.Dyna,
                CardLocation.MonsterZone, 1);
            if (state == "two" || state == "negated" || state == "Colossus")
            {
                int other = state == "two" ? Jowgen : state == "Colossus" ? Colossus : Imp;
                enemy.MonsterZone[1] = Card(other, CardLocation.MonsterZone, 1);
                enemy.MonsterZone[1].Sequence = 1;
            }
            var menu = StarterMenu(reverse);
            if (state == "two" || state == "search only")
            {
                Check(_ai.OnSelectIdleCmd(menu).Action != MainPhaseAction.MainAction.Activate,
                    "Conserve Impermanence for Guardian with " + state);
                continue;
            }
            ClearLock(menu, target, reverse, state == "negated");
            menu = StarterMenu(!reverse);
            var action = _ai.OnSelectIdleCmd(menu);
            if (state == "negated")
            {
                Check(action.Action != MainPhaseAction.MainAction.Summon && !_ai.HaveSelectedCards(),
                    "Do not Normal Summon a Guardian material through a surviving lock");
                continue;
            }
            int normal = id == Imp ? Imp : MaxxC;
            Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == normal,
                "Resume the Guardian setup only after Dyna is disabled");
            Deploy(normal, 0, true);
            var spell = _bot.Hand.Single(c => c.Id == Poly);
            menu = ProbeMenu();
            Offer(menu, spell, 0);
            Check(_ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
                "Take the new Polymerization offer for Guardian Chimera");
        }
    }

    private static void GuardianPriority()
    {
        foreach (int id in new[] { Mirror, Gazelle, Patchwork })
        foreach (bool reverse in new[] { false, true })
        {
            Fresh(Ash, MaxxC, id == Patchwork ? Wing : Called, Poly, id, Called);
            _duel.Turn = 2;
            _duel.Fields[1].MonsterZone[0] = Card(89631139, CardLocation.MonsterZone, 1);
            if (id == Patchwork) _duel.Fields[1].Hand.Add(Card(0, CardLocation.Hand, 1));
            var menu = StarterMenu(reverse);
            var starter = _bot.Hand.Single(c => c.Id == id);
            var action = _ai.OnSelectIdleCmd(menu);
            if (id != Patchwork)
            {
                Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index] == starter,
                    "Keep " + starter.Name + " ahead of a hand trap Normal Summon");
                continue;
            }
            Check(action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index] == starter,
                "Resolve a live Patchwork before committing a hand trap to Guardian");
            PlayFromHand(starter);
            Chain(starter);
            Resolve(true);
            Send(starter);
            menu = StarterMenu(!reverse);
            action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == MaxxC,
                "A stopped Patchwork leaves the original Guardian line live");
        }
    }

    private static void SwordsoulBoard(bool synchro)
    {
        _duel.Player = 1;
        var enemy = _duel.Fields[1];
        var monk = enemy.MonsterZone[5] = Card(Monk, CardLocation.MonsterZone, 1);
        monk.Sequence = 5;
        monk.IsSpecialSummoned = true;
        if (synchro)
        {
            enemy.Banished.Add(Card(Vishuda, CardLocation.Removed, 1));
            enemy.Graveyard.Add(Card(Taia, CardLocation.Grave, 1));
            enemy.MonsterZone[0] = Card(Chixiao, CardLocation.MonsterZone, 1);
            enemy.MonsterZone[0].IsSpecialSummoned = true;
        }
        else enemy.Graveyard.Add(Card(Vishuda, CardLocation.Grave, 1));
        for (int i = 0; i < (synchro ? 3 : 4); ++i) enemy.Hand.Add(Card(0, CardLocation.Hand, 1));
    }

    private static int AshReply()
    {
        var cards = _bot.Hand.Where(c => c.Id == Ash).ToArray();
        return _ai.OnSelectChain(cards, new int[cards.Length], new bool[cards.Length]);
    }

    private static void TaiaResponse()
    {
        foreach (string state in new[] { "Chixiao", "Taia", "reverse", "duplicate Ash", "no spell",
            "no Guardian", "starter", "four names", "two names", "three names" })
        {
            int fourth = state == "duplicate Ash" ? Ash : state == "starter" ? Mirror :
                state == "three names" || state == "four names" ? Imp : Called;
            Fresh(Wing, Ash, state == "no spell" ? Duster : Poly, fourth, state == "four names" ? Tao : Called);
            SwordsoulBoard(true);
            if (state == "no Guardian")
                foreach (var card in _bot.ExtraDeck.Where(c => c.Id == Guardian).ToList()) _bot.ExtraDeck.Remove(card);
            var search = _duel.Fields[1].MonsterZone[0];
            var mill = _duel.Fields[1].Graveyard.Single();
            if (state == "reverse") ChainDescription(mill, 0);
            if (state != "Taia") Chain(search);
            if (state != "Chixiao" && state != "reverse") ChainDescription(mill, 0);
            bool hold = state == "two names" || state == "three names";
            Check((AshReply() < 0) == hold && !_ai.HaveSelectedCards(),
                "Only conserve a scarce Guardian material against the Taia mill above Chixiao with " + state);
        }
    }

    private static void RemoveMain(params ClientCard[] cards)
    {
        var remaining = _deck.Cards.GroupBy(c => c.Id).SelectMany(g => g.Take(_bot.GetCardCountInDeck(g.Key))).ToList();
        foreach (var card in cards)
        {
            remaining.Remove(remaining.First(c => c.Id == card.Id));
            _bot.Deck.RemoveAt(_bot.Deck.Count - 1);
        }
        _bot.SetInitialDeck(remaining);
    }

    private static void AddMainToHand(params ClientCard[] cards)
    {
        RemoveMain(cards);
        foreach (var card in cards)
            _duel.AddCard(CardLocation.Hand, card, 0, -1, (int)CardPosition.FaceDownDefence, card.Id);
    }

    private static void DrawMain(params int[] ids)
    {
        AddMainToHand(ids.Select(id => Card(id)).ToArray());
        _ai.OnDraw(0);
    }

    private static void ResolveTaiaAndDraw(int draw)
    {
        var enemy = _duel.Fields[1];
        _duel.SolvingChainIndex = 2;
        enemy.Graveyard.Add(Card(87052196, CardLocation.Grave, 1));
        _ai.OnChainSolved(2);
        _duel.SolvingChainIndex = 1;
        enemy.Hand.Add(Card(0, CardLocation.Hand, 1));
        _ai.OnChainSolved(1);
        End();
        _duel.Turn = 2;
        _duel.Player = 0;
        _duel.Phase = DuelPhase.Draw;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        DrawMain(draw);
        _duel.Phase = DuelPhase.Main1;
        _ai.OnNewPhase();
    }

    private static void PatchworkAfterTaia()
    {
        foreach (string state in new[] { "spare name", "search", "negated" })
        {
            Fresh(Wing, Ash, Patchwork, Called, state == "spare name" ? Tao : Called);
            SwordsoulBoard(true);
            var enemy = _duel.Fields[1];
            Chain(enemy.MonsterZone[0]);
            ChainDescription(enemy.Graveyard.Single(), 0);
            if (state == "spare name")
            {
                Check(AshReply() == 0, "Wing, Tao and the searchable Imp leave three names after spending Ash");
                continue;
            }
            Check(AshReply() == -1, "Patchwork adds just one new monster name, so Wing still needs Ash");
            ResolveTaiaAndDraw(Duster);
            var menu = StarterMenu(false);
            var action = _ai.OnSelectIdleCmd(menu);
            var patch = _bot.Hand.Single(c => c.Id == Patchwork);
            Check(action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index] == patch,
                "Use the live Patchwork after drawing a non-monster");
            PlayFromHand(patch);
            ChainDescription(patch, 0);
            if (state == "negated")
            {
                Resolve(true);
                Send(patch);
                action = _ai.OnSelectIdleCmd(StarterMenu(true));
                Check(action.Action != MainPhaseAction.MainAction.Summon && !_bot.Hand.Any(c => c.IsCode(Poly, Imp)),
                    "A stopped Patchwork supplies neither the Fusion spell nor the third material");
                continue;
            }
            _duel.SolvingChainIndex = 1;
            var poly = Pick(HintMsg.AddToHand, Card(Poly), Card(Poly));
            var imp = Pick(HintMsg.AddToHand, Card(Imp), Card(Imp), Card(Imp));
            AddMainToHand(poly, imp);
            _ai.OnMove(poly, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
            _ai.OnMove(imp, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
            Resolve(false);
            Send(patch);
            menu = StarterMenu(true);
            action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index] == imp,
                "Normal Summon the searched Edge Imp Chain alongside Wing and Ash in hand");
            Deploy(Imp, 1, true);
            menu = ProbeMenu();
            Offer(menu, poly, 0);
            Check(_ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
                "Use the searched Polymerization only once the third name is available");
            PlayFromHand(poly);
            ChainDescription(poly, 0);
            MakeGuardian(poly, imp, _bot.Hand.Single(c => c.Id == Ash), _bot.Hand.Single(c => c.Id == Wing), true);
        }
    }

    private static void PatchworkWithChain()
    {
        foreach (string state in new[] { "spare", "held Imp", "duplicate Imp" })
        {
            if (state == "spare") Fresh(Imp, Ash, Wing, Tao, Patchwork);
            else Fresh(Imp, Ash, Poly, Patchwork, state == "held Imp" ? Called : Imp);
            SwordsoulBoard(true);
            Chain(_duel.Fields[1].MonsterZone[0]);
            ChainDescription(_duel.Fields[1].Graveyard.Single(), 0);
            if (state == "spare")
            {
                Check(AshReply() == 0, "Imp, Wing and Tao remain distinct after spending Ash");
                continue;
            }
            Check(AshReply() == -1, "Patchwork cannot replace Ash with another copy of " + state);
            if (state == "duplicate Imp") continue;
            ResolveTaiaAndDraw(MaxxC);
            Check(_bot.Hand.Where(c => c.IsMonster()).Select(c => c.CurrentCode).Distinct().Count() == 3,
                "Only the new draw completes Imp, Ash and Maxx C");
            var menu = StarterMenu(true);
            var action = _ai.OnSelectIdleCmd(menu);
            if (action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index].Id == Patchwork)
            {
                var patch = menu.ActivableCards[action.Index];
                PlayFromHand(patch);
                ChainDescription(patch, 0);
                Resolve(true);
                Send(patch);
                menu = StarterMenu(false);
                action = _ai.OnSelectIdleCmd(menu);
            }
            Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == Imp,
                "The original Polymerization and three actual names support the Imp Normal Summon");
        }
    }

    private static void ProtectGuardian(bool reverse)
    {
        var enemy = _duel.Fields[1];
        var ash = Card(Ash, CardLocation.Hand, 1);
        ChainDescription(ash, 0);
        enemy.Hand.RemoveAt(0);
        ash.Location = CardLocation.Grave;
        enemy.Graveyard.Add(ash);
        _ai.OnMove(ash, 1, (int)CardLocation.Hand, 1, (int)CardLocation.Grave);
        var copies = _bot.Hand.Where(c => c.Id == Called).ToArray();
        if (reverse) Array.Reverse(copies);
        int answer = _ai.OnSelectChain(copies, new int[copies.Length], new bool[copies.Length]);
        Check(answer >= 0 && answer < copies.Length, "Chain Called by the Grave to Ash on Guardian");
        var called = copies[answer];
        PlayFromHand(called);
        ChainDescription(called, 0);
        var targets = enemy.Graveyard.ToList();
        if (reverse) targets.Reverse();
        Check(Pick(HintMsg.Remove, targets.ToArray()) == ash, "Banish the discarded Ash instead of a spent Wyrm");
        _duel.CurrentChainInfo.Last().Targets.Add(ash);
        _duel.SolvingChainIndex = 3;
        enemy.Graveyard.Remove(ash);
        ash.Location = CardLocation.Removed;
        enemy.Banished.Add(ash);
        _ai.OnMove(ash, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
        _ai.OnChainSolved(3);
        _duel.SolvingChainIndex = 2;
        _duel.NegatedChainIndexList.Add(2);
        _ai.OnChainSolved(2);
    }

    private static void SwordsoulDraw()
    {
        foreach (string state in new[] { "spent", "Monk", "Taia", "opposing Ash", "no third name" })
        foreach (bool reverse in new[] { false, true })
        {
            Fresh(Wing, Ash, Poly, Called, Called);
            SwordsoulBoard(state != "Monk");
            var enemy = _duel.Fields[1];
            var ash = _bot.Hand.Single(c => c.Id == Ash);
            if (state != "Monk")
            {
                Chain(enemy.MonsterZone[0]);
                if (state == "spent")
                {
                    Check(AshReply() == 0, "Answer an exposed Chixiao search");
                    ChainDescription(ash, 0);
                    Send(ash);
                    _duel.NegatedChainIndexList.Add(1);
                }
                else
                {
                    ChainDescription(enemy.Graveyard.Single(), 0);
                    Check(AshReply() == -1, "The upper Taia link cannot stop Chixiao's search");
                    enemy.Graveyard.Add(Card(87052196, CardLocation.Grave, 1)); // Ashuna milled by Taia
                    enemy.Hand.Add(Card(0, CardLocation.Hand, 1));
                }
                _duel.SolvingChainIndex = 2;
                _ai.OnChainSolved(2);
                _duel.SolvingChainIndex = 1;
                _ai.OnChainSolved(1);
                End();
            }
            _duel.Turn = 2;
            _duel.Player = 0;
            _duel.Phase = DuelPhase.Draw;
            _ai.OnNewTurn();
            _ai.OnNewPhase();
            DrawMain(state == "no third name" ? Duster : MaxxC);
            _duel.Phase = DuelPhase.Main1;
            _ai.OnNewPhase();
            var menu = StarterMenu(reverse);
            foreach (var copy in _bot.Hand.Where(c => c.Id == Called)) Offer(menu, copy, 0);
            var action = _ai.OnSelectIdleCmd(menu);
            if (state == "spent" || state == "no third name")
            {
                Check(_bot.Graveyard.Contains(ash) == (state == "spent") &&
                    action.Action == MainPhaseAction.MainAction.SetSpell && menu.SpellSetableCards[action.Index].Id == Called,
                    "Keep the Normal Summon when only two Guardian names remain after " + state);
                continue;
            }
            Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == MaxxC,
                "Only the actual Maxx C draw supplies the third Guardian name against " + state);
            var body = Deploy(MaxxC, 1, true);
            var fusion = _bot.Hand.Single(c => c.Id == Poly);
            menu = ProbeMenu();
            foreach (var card in _bot.Hand.Where(c => c.Id == Poly || c.Id == Called)) Offer(menu, card, 0);
            action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index] == fusion,
                "Spend Polymerization once the Normal Summon supplies a field material");
            PlayFromHand(fusion);
            ChainDescription(fusion, 0);
            var guardian = MakeGuardian(fusion, body, ash, _bot.Hand.Single(c => c.Id == Wing), reverse);
            Check(_bot.Graveyard.Contains(fusion) && Accept(guardian), "Trigger Guardian with Polymerization in the graveyard");
            Chain(guardian);
            if (state == "opposing Ash") ProtectGuardian(reverse);
            _duel.SolvingChainIndex = 1;
            DrawMain(Gazelle, Mirror);
            var options = enemy.GetFaceupMonsters().ToList();
            if (reverse) options.Reverse();
            var expected = enemy.MonsterZone[0] ?? enemy.MonsterZone[5];
            Check(Pick(HintMsg.Destroy, options.ToArray()) == expected,
                "After two draws destroy only " + expected.Name + " with Guardian");
            _ai.OnChainSolved(1);
            End();
            Check(!_ai.HaveSelectedCards(), "No Guardian selection survives chain end");
        }
    }

    private static void RedirectedAsh()
    {
        foreach (bool olderCopy in new[] { true, false })
        foreach (bool reverse in new[] { false, true })
        {
            Fresh(Called, Called);
            var enemy = _duel.Fields[1];
            var previous = Card(Ash, CardLocation.Grave, 1);
            _duel.Player = 1;
            if (olderCopy)
            {
                enemy.Graveyard.Add(Card(Vishuda, CardLocation.Grave, 1));
                enemy.Graveyard.Add(previous);
                enemy.SpellZone[0] = Card(30241314, CardLocation.SpellZone, 1); // Macro Cosmos
            }
            else
            {
                var shifter = Card(91800273, CardLocation.Hand, 1);
                Chain(shifter);
                shifter.Location = CardLocation.Grave;
                enemy.Graveyard.Add(shifter);
                _ai.OnMove(shifter, 1, (int)CardLocation.Hand, 1, (int)CardLocation.Grave);
                Resolve(false);
            }
            enemy.MonsterZone[5] = Card(Monk, CardLocation.MonsterZone, 1);
            enemy.MonsterZone[5].Sequence = 5;
            _duel.Player = 0;
            _duel.Turn = 2;
            _ai.OnNewTurn();
            _ai.OnNewPhase();
            Chain(Deploy(Guardian, 0));
            var ash = Card(Ash, CardLocation.Hand, 1);
            ChainDescription(ash, 0);
            ash.Location = CardLocation.Removed;
            enemy.Banished.Add(ash);
            _ai.OnMove(ash, 1, (int)CardLocation.Hand, 1, (int)CardLocation.Removed);
            var copies = _bot.Hand.ToArray();
            if (reverse) Array.Reverse(copies);
            int reply = _ai.OnSelectChain(copies, new int[2], new bool[2]);
            if (!olderCopy)
            {
                Check(reply == -1 && !_ai.HaveSelectedCards(), "A banished Ash leaves only Shifter as a legal but useless target");
                continue;
            }
            Check(reply >= 0 && reply < copies.Length, "Another copy in the graveyard still answers the banished Ash");
            PlayFromHand(copies[reply]);
            ChainDescription(copies[reply], 0);
            var targets = enemy.Graveyard.ToList();
            if (reverse) targets.Reverse();
            Check(Pick(HintMsg.Remove, targets.ToArray()) == previous && !_ai.HaveSelectedCards(),
                "Called by the Grave takes the matching physical copy, leaving no queued selection");
        }
    }

    private static void DuplicateCalled()
    {
        foreach (string state in new[] { "no back row", "Wyrm only in grave", "unprotected Guardian",
            "disabled Guardian", "empty", "protected Guardian", "disabled Wyrm",
            "two protected Guardians", "second Guardian disabled", "Guardian and King" })
        foreach (bool reverse in new[] { false, true })
        {
            bool guardian = state.Contains("Guardian");
            if (guardian) Fresh(Called, Called, state == "unprotected Guardian" ? Fusion : Poly);
            else Fresh(Wing, Poly, Called, Called, MaxxC);
            _duel.Turn = 2;
            var enemy = _duel.Fields[1];
            enemy.Graveyard.Add(Card(Taia, CardLocation.Grave, 1));
            int id = state == "Wyrm only in grave" ? 89631139 : reverse ? Monk : Chixiao;
            int slot = id == Monk ? 5 : 0;
            var monster = enemy.MonsterZone[slot] = Card(id, CardLocation.MonsterZone, 1);
            monster.Sequence = slot;
            if (state == "disabled Wyrm")
                typeof(ClientCard).GetProperty("Disabled").SetValue(monster, 1, null);
            if (state != "no back row")
            {
                var hidden = enemy.SpellZone[2] = Card(0, CardLocation.SpellZone, 1);
                hidden.Position = (int)CardPosition.FaceDownDefence;
                hidden.Sequence = 2;
            }
            if (guardian)
            {
                Send(_bot.Hand.Last());
                var body = Deploy(Guardian, 0);
                if (state == "disabled Guardian")
                    typeof(ClientCard).GetProperty("Disabled").SetValue(body, 1, null);
                if (state == "two protected Guardians" || state == "second Guardian disabled")
                {
                    var secondGuardian = Deploy(Guardian, 4);
                    if (state == "second Guardian disabled")
                        typeof(ClientCard).GetProperty("Disabled").SetValue(secondGuardian, 1, null);
                }
                if (state == "Guardian and King")
                    Deploy(King, 4);
            }
            var menu = StarterMenu(reverse);
            var action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.SetSpell && menu.SpellSetableCards[action.Index].Id == Called,
                "Keep one Called by the Grave set with " + state);
            var first = menu.SpellSetableCards[action.Index];
            _bot.Hand.Remove(first);
            _duel.AddCard(CardLocation.SpellZone, first, 0, 0, (int)CardPosition.FaceDownDefence, Called);
            _ai.OnMove(first, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
            menu = StarterMenu(!reverse);
            action = _ai.OnSelectIdleCmd(menu);
            bool hold = state == "empty" || state == "protected Guardian" ||
                state == "two protected Guardians" || state == "disabled Wyrm";
            bool second = action.Action == MainPhaseAction.MainAction.SetSpell &&
                menu.SpellSetableCards[action.Index] == _bot.Hand.Single(c => c.Id == Called);
            Check(hold ? action.Action == MainPhaseAction.MainAction.ToBattlePhase ||
                action.Action == MainPhaseAction.MainAction.ToEndPhase : second,
                "Avoid providing the second Blackout target only when relevant with " + state);
            if (!hold) continue;
            enemy.SpellZone[2] = null;
            _duel.Turn += 2;
            _ai.OnNewTurn();
            _ai.OnNewPhase();
            menu = StarterMenu(reverse);
            action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.SetSpell && menu.SpellSetableCards[action.Index].Id == Called,
                "The second copy becomes available again without opposing back row");
        }
    }

    private static void RecordTarget(ClientCard card)
    {
        _duel.LastChainTargets.Clear();
        _duel.LastChainTargets.Add(card);
        _duel.ChainTargets.Add(card);
        _duel.ChainTargetOnly.Add(card);
        _duel.CurrentChainInfo.Last().Targets.Add(card);
    }

    private static ClientCard[] SwordsoulFollowup(bool duster, bool reverse, bool drawAsh = false)
    {
        Fresh(Wing, Ash, Poly, Called, Called, duster ? Duster : MaxxC);
        var enemy = _duel.Fields[1];
        _duel.Turn = 2;
        if (duster)
        {
            Send(_bot.Hand.Single(c => c.Id == Duster));
            enemy.MonsterZone[0] = Card(Chixiao, CardLocation.MonsterZone, 1);
            enemy.MonsterZone[5] = Card(Monk, CardLocation.MonsterZone, 1);
            enemy.MonsterZone[5].Sequence = 5;
        }
        else
        {
            foreach (var card in _bot.Hand.Where(c => c.Id != Called).ToList()) Send(card);
            Deploy(Guardian, 2);
            DrawMain(Mirror, drawAsh ? Ash : Mirror);
            enemy.LifePoints = 5700;
            foreach (int id in new[] { Chixiao, Monk }) _duel.AddCard(CardLocation.Grave, id, 1, -1, (int)CardPosition.FaceUpAttack);
            for (int i = 0; i < 3; ++i) _duel.AddCard(CardLocation.SpellZone, 0, 1, i, (int)CardPosition.FaceDownDefence);
        }
        _duel.AddCard(CardLocation.Grave, Taia, 1, -1, (int)CardPosition.FaceUpAttack);
        var copies = _bot.Hand.Where(c => c.Id == Called).ToArray();
        for (int i = 0; i < copies.Length; ++i)
        {
            _bot.Hand.Remove(copies[i]);
            _duel.AddCard(CardLocation.SpellZone, copies[i], 0, i + 1, (int)CardPosition.FaceDownDefence, Called);
            _ai.OnMove(copies[i], 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
        }
        _duel.Player = 1;
        _duel.Turn = 3;
        // The opponent has already summoned Mo Ye and still has its reveal cost.
        for (int i = 0; i < 2; ++i) enemy.Hand.Add(Card(0, CardLocation.Hand, 1));
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        if (reverse) Array.Reverse(copies);
        return copies;
    }

    private static void ActivateCalled(ClientCard copy, ClientCard target, bool reverse)
    {
        int previous = copy.Position;
        copy.Position = (int)CardPosition.FaceUpAttack;
        _ai.OnPosChange(copy, previous, copy.Position);
        ChainDescription(copy, 0);
        var candidates = _duel.Fields[1].Graveyard.Where(c => c.IsMonster()).ToList();
        if (reverse) candidates.Reverse();
        Check(Pick(HintMsg.Remove, candidates.ToArray()) == target && !_ai.HaveSelectedCards(),
            "Select the exact " + target.Name + " once for Called by the Grave");
        RecordTarget(target);
    }

    private static void BanishFromGrave(ClientCard card)
    {
        _duel.RemoveCard(CardLocation.Grave, card, 1, card.Sequence);
        _duel.AddCard(CardLocation.Removed, card, 1, -1, (int)CardPosition.FaceUpAttack, card.Id);
        _ai.OnMove(card, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
    }

    private static void ShuffleCalled(ClientCard card)
    {
        _duel.RemoveCard(CardLocation.SpellZone, card, 0, card.Sequence);
        _duel.AddCard(CardLocation.Deck, card, 0, -1, (int)CardPosition.FaceDownDefence, Called);
        _ai.OnMove(card, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Deck);
    }

    private static void CrossoutCalled()
    {
        var enemy = _duel.Fields[1];
        enemy.Hand.RemoveAt(0);
        var crossout = enemy.SpellZone[4] = Card(65681983, CardLocation.SpellZone, 1);
        crossout.Sequence = 4;
        ChainDescription(crossout, 0);
        _duel.CurrentChainInfo.Last().Announces.Add(Called);
        _duel.SolvingChainIndex = _duel.CurrentChain.Count;
        var banished = Card(Called, CardLocation.Removed, 1);
        enemy.Banished.Add(banished);
        _ai.OnMove(banished, 1, (int)CardLocation.Deck, 1, (int)CardLocation.Removed);
        _ai.OnChainSolved(_duel.SolvingChainIndex);
    }

    private static void EnemyToGrave(ClientCard card, int revealedId)
    {
        var origin = card.Location;
        _duel.RemoveCard(origin, card, 1, card.Sequence);
        _duel.AddCard(CardLocation.Grave, card, 1, -1, (int)CardPosition.FaceUpAttack, revealedId);
        _ai.OnMove(card, 1, (int)origin, 1, (int)CardLocation.Grave);
    }

    private static void MoYeShuffle()
    {
        foreach (string state in new[] { "Duster", "other target", "shuffle", "draw first", "Crossout" })
        foreach (bool reverse in new[] { false, true })
        {
            var copies = SwordsoulFollowup(state == "Duster", reverse);
            var enemy = _duel.Fields[1];
            var moYe = enemy.MonsterZone[1] = Card(MoYe, CardLocation.MonsterZone, 1);
            moYe.Sequence = 1;
            Chain(moYe);
            Check(_ai.OnSelectChain(copies, new int[2], new bool[2]) == -1 && !_ai.HaveSelectedCards(),
                "The token effect has no Mo Ye in the graveyard to banish");
            Resolve(false);
            EnemyToGrave(moYe, MoYe);
            var synchro = enemy.MonsterZone[1] = Card(state == "Duster" ? Chixiao : Baxia, CardLocation.MonsterZone, 1);
            synchro.Sequence = 1;
            synchro.IsSpecialSummoned = true;
            var threatened = _bot.SpellZone[state == "draw first" ? 1 : 2];
            if (state == "draw first") ChainDescription(moYe, 0);
            Chain(synchro);
            if (state != "Duster") RecordTarget(state == "other target" ? enemy.SpellZone[0] : threatened);
            if (state != "draw first") ChainDescription(moYe, 0);
            if (state == "Duster")
            {
                var ash = _bot.Hand.Single(c => c.Id == Ash);
                var offers = new[] { copies[0], copies[1], ash };
                if (reverse) Array.Reverse(offers);
                Check(_ai.OnSelectChain(offers, new int[3], new bool[3]) == Array.IndexOf(offers, ash),
                    "After Duster use Ash on the Mo Ye draw above Chixiao");
                continue;
            }
            int reply = _ai.OnSelectChain(copies, new int[2], new bool[2]);
            if (state == "other target")
            {
                Check(reply == -1 && !_ai.HaveSelectedCards(), "Keep both unthreatened copies when Baxia targets its own card");
                continue;
            }
            Check(reply == Array.IndexOf(copies, threatened), "Chain the set copy targeted by Baxia with " + state);
            ActivateCalled(threatened, moYe, reverse);
            if (state == "Crossout")
            {
                CrossoutCalled();
                _duel.NegatedChainIndexList.Add(3);
            }
            _duel.SolvingChainIndex = 3;
            if (state != "Crossout")
            {
                BanishFromGrave(moYe);
                _duel.NegatedChainIndexList.Add(state == "draw first" ? 1 : 2);
            }
            _ai.OnChainSolved(3);
            for (int i = 2; i > 0; --i)
            {
                _duel.SolvingChainIndex = i;
                if (_duel.CurrentChainInfo[i - 1].IsActivateCode(Baxia))
                {
                    ShuffleCalled(threatened);
                }
                else if (state == "Crossout") enemy.Hand.Add(Card(0, CardLocation.Hand, 1));
                _ai.OnChainSolved(i);
            }
            if (state == "Crossout") EnemyToGrave(enemy.SpellZone[4], 65681983);
            End();
            var spare = copies.Single(c => c != threatened);
            Check(spare.IsFacedown() && _ai.OnSelectChain(new[] { spare }, new int[1], new bool[1]) == -1 &&
                !_ai.HaveSelectedCards(), "Keep the surviving set copy after " + state);
        }
    }

    private static void BaxiaRevival()
    {
        foreach (string state in new[] { "shuffle", "removed", "Taia", "second Taia", "Mo Ye", "self" })
        foreach (bool reverse in new[] { false, true })
        {
            var copies = SwordsoulFollowup(false, reverse);
            var enemy = _duel.Fields[1];
            var baxia = enemy.MonsterZone[0] = Card(Baxia, CardLocation.MonsterZone, 1);
            baxia.IsSpecialSummoned = true;
            if (state == "shuffle")
            {
                Chain(baxia);
                RecordTarget(copies[1]);
                Check(_ai.OnSelectChain(copies, new int[2], new bool[2]) == -1 && !_ai.HaveSelectedCards(),
                    "Baxia's shuffle alone gives Called no revival target");
                continue;
            }
            if (state == "Taia" || state == "Mo Ye")
            {
                ShuffleCalled(copies[1]);
                copies = new[] { copies[0] };
            }
            if (state == "Mo Ye" || state == "self")
                _duel.AddCard(CardLocation.Grave, MoYe, 1, -1, (int)CardPosition.FaceUpAttack);
            if (state == "second Taia" || state == "removed")
                _duel.AddCard(CardLocation.Grave, Taia, 1, -1, (int)CardPosition.FaceUpAttack);
            var target = enemy.Graveyard.Last(c => c.Id == (state == "Mo Ye" || state == "self" ? MoYe : Taia));
            var chixiao = state == "removed" ? Card(Chixiao, CardLocation.MonsterZone, 1) : null;
            if (chixiao != null)
            {
                enemy.MonsterZone[1] = chixiao;
                chixiao.Sequence = 1;
            }
            Chain(baxia, 1);
            var destroy = state == "self" ? baxia : enemy.SpellZone[0];
            RecordTarget(destroy);
            RecordTarget(target);
            if (chixiao != null)
            {
                Chain(chixiao, 1);
                BanishFromGrave(target);
                RecordTarget(baxia);
            }
            int reply = _ai.OnSelectChain(copies, new int[copies.Length], new bool[copies.Length]);
            if (state == "removed")
            {
                Check(reply == -1 && !_ai.HaveSelectedCards(),
                    "Do not replace a revival target banished for Chixiao's cost with another Taia");
                continue;
            }
            Check(reply >= 0 && reply < copies.Length, "Chain Called to Baxia's two revival targets with " + state);
            ActivateCalled(copies[reply], target, reverse);
            _duel.SolvingChainIndex = 2;
            BanishFromGrave(target);
            _ai.OnChainSolved(2);
            _duel.SolvingChainIndex = 1;
            // Baxia still destroys the first target even though it cannot revive the second.
            EnemyToGrave(destroy, destroy == baxia ? Baxia : Called);
            _ai.OnChainSolved(1);
            End();
            Send(copies[reply]);
            Check(!_ai.HaveSelectedCards(), "No pending target after stopping Baxia's revival of " + target.Name);
        }
    }

    private static void MoYeAshPriority()
    {
        foreach (string state in new[] { "safe", "unavailable", "threatened", "Crossout", "disabled Baxia" })
        foreach (bool reverse in new[] { false, true })
        {
            var copies = SwordsoulFollowup(false, reverse, true);
            var ash = _bot.Hand.Single(c => c.Id == Ash);
            var enemy = _duel.Fields[1];
            if (state == "Crossout")
            {
                CrossoutCalled();
                EnemyToGrave(enemy.SpellZone[4], 65681983);
                End();
            }
            // Anti-Spell Fragrance was active when the two Quick-Play Spells were set last turn.
            if (state == "unavailable") enemy.SpellZone[0] = Card(58921041, CardLocation.SpellZone, 1);
            var baxia = enemy.MonsterZone[0] = Card(Baxia, CardLocation.MonsterZone, 1);
            baxia.IsSpecialSummoned = true;
            if (state == "disabled Baxia")
            {
                // Skill Drain resolved after the token appeared. Mo Ye can still draw from the graveyard.
                enemy.SpellZone[0] = Card(82732705, CardLocation.SpellZone, 1);
                enemy.LifePoints -= 1000;
                foreach (var monster in new[] { baxia, _bot.MonsterZone[2] })
                    typeof(ClientCard).GetProperty("Disabled").SetValue(monster, 1, null);
            }
            _duel.AddCard(CardLocation.Grave, MoYe, 1, -1, (int)CardPosition.FaceUpAttack);
            var moYe = enemy.Graveyard.Last();
            var threatened = _bot.SpellZone[2];
            Chain(baxia);
            RecordTarget(state == "safe" ? enemy.SpellZone[0] : threatened);
            ChainDescription(moYe, 0);
            var offers = state == "unavailable" ? new[] { ash } : new[] { ash, copies[0], copies[1] };
            if (reverse) Array.Reverse(offers);
            int reply = _ai.OnSelectChain(offers, new int[offers.Length], new bool[offers.Length]);
            Check(reply == Array.IndexOf(offers, state == "threatened" ? threatened : ash),
                "Prefer an offered, live, targeted Called over Ash on Mo Ye with " + state);
            if (state == "threatened") ActivateCalled(threatened, moYe, reverse);
            else Check(!_ai.HaveSelectedCards(), "No graveyard choice leaks into Ash's response with " + state);
        }
    }

    private static void BanishOwn(ClientCard card)
    {
        var origin = card.Location;
        _duel.RemoveCard(origin, card, 0, card.Sequence);
        _duel.AddCard(CardLocation.Removed, card, 0, -1, (int)CardPosition.FaceUpAttack, card.Id);
        _ai.OnMove(card, 0, (int)origin, 0, (int)CardLocation.Removed);
    }

    private static void DracoBoard(string state)
    {
        Fresh(Wing, Ash, Poly, MaxxC, Called, Mirror);
        var enemy = _duel.Fields[1];
        foreach (var card in _bot.Hand.Where(c => c.IsCode(Wing, Ash, Poly, MaxxC)).ToList()) Send(card);
        var set = _bot.Hand.Single(c => c.Id == Called);
        _bot.Hand.Remove(set);
        _duel.AddCard(CardLocation.SpellZone, set, 0, 2, (int)CardPosition.FaceDownDefence, Called);
        var mirror = _bot.Hand.Single();
        Send(mirror);
        // The historical turn-four Called expires before turn six. A turn-five copy still applies.
        _duel.Turn = state == "Mirror negated" ? 5 : 4;
        _duel.Player = _duel.Turn % 2;
        _ai.OnNewTurn();
        var called = enemy.SpellZone[0] = Card(Called, CardLocation.SpellZone, 1);
        ChainDescription(called, 0);
        RecordTarget(mirror);
        _duel.SolvingChainIndex = 1;
        BanishOwn(mirror);
        Resolve(false);
        EnemyToGrave(called, Called);
        while (_duel.Turn < 6)
        {
            ++_duel.Turn;
            _duel.Player = _duel.Turn % 2;
            _ai.OnNewTurn();
        }
        _bot.LifePoints = 1200;
        enemy.LifePoints = 5200;
        foreach (int id in new[] { Baxia, Draco, Chengying })
        {
            int slot = enemy.GetMonsterCount();
            var monster = enemy.MonsterZone[slot] = Card(id, CardLocation.MonsterZone, 1);
            monster.Sequence = slot;
            monster.IsSpecialSummoned = true;
        }
        enemy.Hand.Add(Card(0, CardLocation.Hand, 1));
        _duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        foreach (int id in new[] { Chixiao, Monk, Taia, MoYe, Vishuda })
            _duel.AddCard(CardLocation.Grave, id, 1, -1, (int)CardPosition.FaceUpAttack);
        foreach (int id in new[] { 98159737, MoYe })
            _duel.AddCard(CardLocation.Removed, id, 1, -1, (int)CardPosition.FaceUpAttack);
        typeof(ClientCard).GetProperty("Attack").SetValue(enemy.MonsterZone[2], 3300, null);
        DrawMain(Gazelle);
        var guardian = Deploy(Guardian, 2);
        if (state == "spent")
        {
            Chain(guardian);
            Chain(enemy.MonsterZone[1]);
            _duel.SolvingChainIndex = 2;
            BanishOwn(guardian);
            _ai.OnChainSolved(2);
            _duel.SolvingChainIndex = 1;
            DrawMain(Mirror, Mirror);
            EnemyToGrave(enemy.SpellZone[0], 14821890);
            _ai.OnChainSolved(1);
            End();
        }
        else
        {
            Send(guardian);
            int spare = state == "Tao" ? Tao : state == "Fiend" ? Imp : Mirror;
            AddMainToHand(Card(Mirror), Card(spare));
        }
        if (state == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(enemy.MonsterZone[1], 1, null);
        if (state == "Dyna") _duel.AddCard(CardLocation.MonsterZone, ChimeraExecutor.CardId.Dyna, 1, 3, (int)CardPosition.FaceUpAttack);
        if (state == "Iron Wall") _duel.AddCard(CardLocation.SpellZone, 30459350, 1, 1, (int)CardPosition.FaceUpAttack);
        if (state == "no Wing") RemoveMain(Card(Wing), Card(Wing));
        if (state == "no spare") Send(_bot.Hand.First(c => c.Id == Mirror));
        if (state == "Maxx C")
        {
            var maxx = Card(MaxxC, CardLocation.Hand, 1);
            Chain(maxx);
            EnemyToGrave(maxx, MaxxC);
            Resolve(false);
        }
        _ai.OnNewPhase();
    }

    private static void DracoNormal()
    {
        foreach (string state in new[] { "disabled", "Mirror negated", "Iron Wall", "Dyna", "no Wing",
            "no spare", "Fiend", "Maxx C", "live", "Tao", "spent" })
        foreach (bool reverse in new[] { false, true })
        {
            DracoBoard(state);
            var menu = StarterMenu(reverse);
            if (state != "Iron Wall") Offer(menu, _bot.SpellZone[2], 0);
            var action = _ai.OnSelectIdleCmd(menu);
            int expected = state == "live" || state == "Tao" || state == "Maxx C" ? Mirror : Gazelle;
            Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == expected,
                "Choose " + Card(expected).Name + " for the Normal Summon against Draco with " + state);
            if (state == "spent")
            {
                _duel.Turn += 2;
                _ai.OnNewTurn();
                _ai.OnNewPhase();
                menu = StarterMenu(!reverse);
                Offer(menu, _bot.SpellZone[2], 0);
                action = _ai.OnSelectIdleCmd(menu);
                Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == Mirror,
                    "Draco's banish is available again on a new turn");
            }
        }
    }

    private static void DracoRecovery()
    {
        foreach (bool reverse in new[] { false, true })
        {
            DracoBoard("live");
            var enemy = _duel.Fields[1];
            var menu = StarterMenu(reverse);
            var called = _bot.SpellZone[2];
            Offer(menu, called, 0);
            var action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == Mirror,
                "At 1200 LP keep the only Beast in hand against Draco");
            var mirror = Deploy(Mirror, 2, true, menu.SummonableCards[action.Index]);
            menu = ProbeMenu();
            Offer(menu, called, 0);
            Offer(menu, mirror, Mirror * 16);
            action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index] == mirror,
                "Tribute Mirror for cost before Draco can banish it");
            Chain(mirror);
            Send(mirror);
            _duel.SolvingChainIndex = 1;
            var pool = new[] { Card(Gazelle), Card(Wing), Card(Coatl) };
            if (reverse) Array.Reverse(pool);
            var wing = Pick(HintMsg.SpSummon, pool);
            Check(wing.Id == Wing, "Select Wing from the Deck for the search");
            Deploy(Wing, 2, false, wing);
            Resolve(false);
            Check(Accept(wing), "Use Wing's on-summon search");
            Chain(wing);
            Chain(enemy.MonsterZone[1]);
            _duel.SolvingChainIndex = 2;
            BanishOwn(wing);
            _ai.OnChainSolved(2);
            _duel.SolvingChainIndex = 1;
            var search = new[] { Card(Gazelle), Card(Gazelle), Card(Fusion), Card(Fusion), Card(Fusion) };
            if (reverse) Array.Reverse(search);
            var fusion = Pick(HintMsg.AddToHand, search);
            Check(fusion.Id == Fusion, "Draco removes Wing without negating the Fusion search");
            var extra = _ai.OnSelectCard(search.Where(c => c.Id == Gazelle).ToList(), 0, 1, HintMsg.AddToHand, true);
            Check(extra.Count == 1 && extra[0].Id == Gazelle, "Add the second Gazelle on Wing's finishable prompt");
            AddMainToHand(fusion, extra[0]);
            _ai.OnChainSolved(1);
            End();
            Chain(enemy.MonsterZone[2]);
            Check(_ai.OnSelectChain(new[] { called, fusion }, new[] { 0, Fusion * 16 }, new bool[2]) == -1,
                "Keep Fusion in hand while Chengying can still banish from the field");
            _duel.SolvingChainIndex = 1;
            BanishOwn(called);
            BanishOwn(_bot.Graveyard.Single(c => c.Id == Guardian));
            Resolve(false);
            menu = ProbeMenu();
            Offer(menu, fusion, Fusion * 16);
            menu.SpellSetableCards.Add(fusion);
            action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index] == fusion,
                "Use the fresh Fusion offer after Chengying resolves");
            PlayFromHand(fusion);
            Chain(fusion);
            _duel.SolvingChainIndex = 1;
            var boss = Pick(HintMsg.SpSummon, _bot.ExtraDeck.Where(c => c.Id == Berfomet).ToArray());
            Check(boss.Id == Berfomet, "Fuse two different races for Berfomet");
            var materials = _bot.Hand.ToList();
            if (reverse) materials.Reverse();
            var first = Pick(HintMsg.FusionMaterial, materials.ToArray());
            var second = Pick(HintMsg.FusionMaterial, materials.Where(c => c.Id != first.Id).ToArray());
            Check(new[] { first.Id, second.Id }.OrderBy(id => id).SequenceEqual(new[] { Gazelle, Mirror }),
                "Use the surviving Mirror and a Gazelle from hand");
            Send(first);
            Send(second);
            Deploy(Berfomet, 2, false, boss);
            Resolve(false);
            Send(fusion);
            Check(_bot.Hand.Single().Id == Gazelle && _bot.Banished.Contains(wing) && Restriction("_fusionOnly"),
                "Keep a Gazelle and the resolved Wing restriction after losing Wing");
        }
    }

    private static void Extensions()
    {
        int failures = 0;
        foreach (var test in new Action[]
        {
            ResolutionLocks, LarsAfterStoppedWing, ApprenticeCost, MirrorDodge, CoatlMove,
            DrawPressure, GuardianOne, GuardianTwo, IllusionAttacks, NegatedReduction,
            DuplicateIllusions, PatchworkBeforeApprentice, ChainRecovery, StrandedDefense, ClearSingleLock,
            SecondLock, UnlockMirror, MirrorReset, GuardianPoly, GuardianQuick, UnlockCoatl, UnlockGuardian, GuardianPriority,
            TaiaResponse, SwordsoulDraw, PatchworkAfterTaia, RedirectedAsh, DuplicateCalled, PatchworkWithChain,
            MoYeShuffle, BaxiaRevival, MoYeAshPriority, DracoNormal, DracoRecovery
        })
        {
            try { test(); }
            catch (Exception ex)
            {
                Console.WriteLine("FAIL " + test.Method.Name + " " + ex);
                failures++;
            }
        }
        if (failures != 0) throw new Exception("Failed groups: " + failures);
    }

    private static void Finishers()
    {
        foreach (int id in new[] { King, Dragostapelia, Lars, Guardian, IllusionBeast })
        {
            foreach (bool reverse in new[] { false, true })
            {
                Fresh();
                _duel.Turn = 3;
                _ai.OnNewTurn();
                _ai.OnNewPhase();
                var boss = Deploy(id, 1);
                var strong = _duel.Fields[1].MonsterZone[0] = Card(14898066, CardLocation.MonsterZone, 1);
                var weak = _duel.Fields[1].MonsterZone[1] = Card(91152256, CardLocation.MonsterZone, 1);
                weak.Sequence = 1;
                _duel.Fields[1].LifePoints = boss.Attack - weak.Attack;
                _duel.Phase = DuelPhase.BattleStep;
                _ai.OnNewPhase();
                var battle = _duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
                battle.AttackableCards.Add(boss);
                var action = _ai.OnSelectBattleCmd(battle);
                var options = reverse ? new[] { weak, strong } : new[] { strong, weak };
                var selected = _ai.OnSelectCard(options, 1, 1, HintMsg.AttackTarget, true);
                Check(action.Action == BattlePhaseAction.BattleAction.Attack && selected.Single() == weak,
                    "Take lethal through the weaker attacker with " + boss.Name);
            }
        }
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
        Extensions();
        MirrorLine();
        StarterAndRecovery();
        PureAndPatchwork();
        Interruptions();
        OpponentTurn();
        Finishers();
        Bosses();
        Staples();
        Console.WriteLine("{0} synthetic Chimera checks passed.", _checks);
    }
}
