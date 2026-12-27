// In a Visual Studio Developer PowerShell, from a WindBot output directory:
// csc /langversion:6 /r:WindBot.exe /out:BESChecks.exe <path-to-this-file>
// .\BESChecks.exe <absolute-path-to-DeckWorkshop\Data\standard\cards.cdb>
// Synthetic GameAI offers only. The duel host supplies legality in real games.
using System;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

internal static class BESChecks
{
    private const int Gray = 18616294, Pathfinder = 97526666, TypeL = 78910832;
    private const int Metal = 41516133, Derringer = 5121528, Mk3 = 82821760, Blaster = 84257883;
    private const int Zelos = 975299, Parade = 4909946, Rush = 66947414;
    private static Duel _duel;
    private static GameAI _ai;
    private static int _checks;

    private static void Start()
    {
        _duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1 };
        var deck = File.ReadLines("Decks/AI_BES.ydk").TakeWhile(s => s != "#extra")
            .Where(s => s.Length > 0 && char.IsDigit(s[0])).Select(s => NamedCard.Get(int.Parse(s))).ToList();
        if (deck.Count != 40 || deck.Contains(null)) throw new Exception("Invalid B.E.S. main deck");
        _duel.Fields[0].Init(deck.Count, 3, 0);
        _duel.Fields[0].SetInitialDeck(deck);
        _duel.Fields[1].Init(40, 0, 1);
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false }), _duel);
        _ai.Executor = new BESExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static ClientCard Card(int id, CardLocation location, int slot = 0, int player = 0)
    {
        return new ClientCard(id, location, slot, (int)CardPosition.FaceUpAttack) { Controller = player };
    }

    private static ClientCard Place(int id, CardLocation location, int slot = 0, int player = 0)
    {
        ClientCard card = Card(id, location, slot, player);
        _duel.AddCard(location, card, player, slot, card.Position, id);
        return card;
    }

    private static void Chain(ClientCard card, int offset)
    {
        _ai.OnChaining(card, card.Controller);
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + offset));
        _duel.LastChainPlayer = card.Controller;
    }

    private static void End()
    {
        _ai.OnChainEnd();
        _duel.LastChainPlayer = -1;
        _duel.SolvingChainIndex = 0;
        _duel.NegatedChainIndexList.Clear();
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
    }

    private static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
        Console.WriteLine("OK " + description);
        ++_checks;
    }

    private static ClientCard Choice(int hint, params ClientCard[] cards)
    {
        return _ai.OnSelectCard(cards, 1, 1, hint, false).Single();
    }

    private static void GrayRoute()
    {
        Start();
        ClientCard gray = Place(Gray, CardLocation.Hand);
        ClientCard rush = Place(Rush, CardLocation.Hand);
        ClientCard metal = Place(Metal, CardLocation.Hand, 2);
        ClientCard earth = Place(Blaster, CardLocation.Hand, 3);
        MainPhase main = _duel.MainPhase;
        main.ActivableCards.Add(rush);
        main.ActivableDescs.Add(-1);
        main.ActivableIndexes.Add(0);
        main.SummonableCards.Add(gray);
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Summon, "Use Gray before the Rush lock");
        _duel.LastSummonPlayer = 0;
        _ai.OnSummoning();
        Check(!_ai.OnSelectEffectYn(rush, -1), "Rush is unavailable after a normal summon");
        _duel.RemoveCard(CardLocation.Hand, gray, 0, gray.Sequence);
        gray = Place(Gray, CardLocation.MonsterZone);
        Check(_ai.OnSelectEffectYn(gray, Gray * 16), "Gray can bridge to Pathfinder");
        Chain(gray, 0);
        Check(Choice(HintMsg.Confirm, earth, metal) == metal, "Reveal DARK instead of EARTH for Pathfinder");
        Chain(Card(14558127, CardLocation.Grave, 0, 1), 0);
        _duel.SolvingChainIndex = 1;
        ClientCard path = Card(Pathfinder, CardLocation.Deck);
        Check(Choice(HintMsg.AddToHand, Card(Derringer, CardLocation.Deck), path) == path,
            "Search Pathfinder from the solving link, independent of the newest link");
        Check(_ai.OnSelectYesNo(Gray * 16 + 2), "Accept Gray's optional summon");
        ClientCard summoned = Place(Pathfinder, CardLocation.Hand);
        Check(Choice(HintMsg.SpSummon, metal, summoned) == summoned, "Summon Pathfinder before Metal");
        End();
        Check(!_ai.OnSelectEffectYn(gray, Gray * 16), "No second Gray search in one turn");
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(_ai.OnSelectEffectYn(gray, Gray * 16), "Gray use resets on the next turn");
        Check(_ai.OnSelectEffectYn(rush, -1), "Normal attempt no longer blocks Rush on a new turn");
        ClientCard fieldPath = Card(Pathfinder, CardLocation.MonsterZone);
        Check(_ai.OnSelectEffectYn(fieldPath, -1), "Pathfinder searches the missing field");
        Place(Zelos, CardLocation.SpellZone, 5);
        Check(!_ai.OnSelectEffectYn(fieldPath, -1), "Preserve Pathfinder when Zelos is live");
    }

    private static void Interrupted()
    {
        Start();
        ClientCard gray = Place(Gray, CardLocation.MonsterZone);
        Check(!_ai.OnSelectEffectYn(gray, -1) && !_ai.HaveSelectedCards(), "Reject Gray without a reveal and no queued choice");
        Place(Blaster, CardLocation.Hand);
        Chain(Card(94145021, CardLocation.Grave, 0, 1), 0);
        _duel.SolvingChainIndex = 1;
        _ai.OnChainSolved(1);
        End();
        Check(!_ai.OnSelectEffectYn(gray, -1), "Resolved Droll stops Gray");
        Check(!_ai.OnSelectEffectYn(Card(Parade, CardLocation.Hand), -1), "Resolved Droll stops Parade search");
        ClientCard derringer = Place(Derringer, CardLocation.MonsterZone, 1);
        ClientCard mk3 = Place(Mk3, CardLocation.Grave);
        Check(_ai.OnSelectEffectYn(derringer, Derringer * 16 + 1), "Revival remains available through Droll");
        Chain(derringer, 1);
        Check(_ai.OnSelectOption(new[] { Derringer * 16 + 2, Derringer * 16 + 3 }) == 1, "Choose revival when search is blocked");
        _duel.SolvingChainIndex = 1;
        Check(Choice(HintMsg.SpSummon, Card(Blaster, CardLocation.Grave), mk3) == mk3, "Revive the offered MK-3");
        End();
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(_ai.OnSelectEffectYn(gray, -1), "Droll expires");
        Check(_ai.OnSelectEffectYn(derringer, -1), "Derringer use resets");
        Chain(derringer, 1);
        Check(_ai.OnSelectOption(new[] { Derringer * 16 + 3, Derringer * 16 + 2 }) == 1, "Read reversed search options");
        _duel.SolvingChainIndex = 1;
        ClientCard zelos = Card(Zelos, CardLocation.Deck);
        Check(Choice(HintMsg.AddToHand, Card(Rush, CardLocation.Deck), zelos) == zelos, "Restore missing Zelos");
        End();
        Place(Blaster, CardLocation.Grave);
        Place(75937826, CardLocation.Grave);
        Place(44954628, CardLocation.Grave);
        Check(!_ai.OnSelectEffectYn(mk3, Mk3 * 16 + 2), "Preserve the graveyard for Derringer next turn");
        _duel.Fields[0].SetInitialDeck(new NamedCard[0]);
        Check(_ai.OnSelectEffectYn(mk3, Mk3 * 16 + 2), "Recycle when Rush has no ships left in the deck");
    }

    private static void ParadeRoute()
    {
        Start();
        ClientCard parade = Place(Parade, CardLocation.SpellZone);
        ClientCard fighter = Place(TypeL, CardLocation.Hand);
        ClientCard metal = Place(Metal, CardLocation.Hand, 1);
        Check(_ai.OnSelectEffectYn(parade, Parade * 16 + 1), "Type-L enables Parade");
        Chain(parade, 1);
        _duel.SolvingChainIndex = 1;
        Check(Choice(HintMsg.Destroy, metal, fighter) == fighter, "Destroy Type-L and preserve a Machine for Gray");
        ClientCard gray = Card(Gray, CardLocation.Deck);
        Check(Choice(HintMsg.SpSummon, Card(TypeL, CardLocation.Deck), gray) == gray, "Fetch Gray from Parade");
        Check(!_ai.OnSelectYesNo(Parade * 16 + 3), "Keep the fighter on our field");
        End();
        Chain(Card(Parade, CardLocation.SpellZone, 0, 1), 1);
        _duel.SolvingChainIndex = 1;
        Check(_ai.Executor.OnSelectCard(new[] { gray, fighter }, 1, 1, HintMsg.SpSummon, false) == null,
            "Opposing Parade prompts are not ours");
        End();
        Chain(Card(Parade, CardLocation.Grave), 2);
        _duel.SolvingChainIndex = 1;
        ClientCard recovered = Card(Rush, CardLocation.Grave);
        Check(Choice(HintMsg.ToField, Card(Rush, CardLocation.Deck), recovered) == recovered,
            "Recover Rush from grave before consuming another copy");
        End();
        ClientCard rush = Place(Rush, CardLocation.SpellZone, 1);
        Place(Zelos, CardLocation.SpellZone, 5);
        _duel.Phase = DuelPhase.End;
        Check(_ai.OnSelectEffectYn(rush, Rush * 16), "End Phase Rush replacement");
        Chain(rush, 0);
        _duel.SolvingChainIndex = 1;
        ClientCard derringer = Card(Derringer, CardLocation.Deck);
        Check(Choice(HintMsg.SpSummon, Card(Blaster, CardLocation.Deck), derringer) == derringer, "Zelos supplies Derringer's counter");
    }

    private static void MetalRoute()
    {
        Start();
        ClientCard metal = Place(Metal, CardLocation.Hand);
        Check(_ai.OnSelectEffectYn(metal, Metal * 16), "Metal can use deck costs");
        Chain(metal, 0);
        ClientCard mk3 = Card(Mk3, CardLocation.Deck);
        ClientCard spare = Card(Derringer, CardLocation.Deck);
        ClientCard hand = Card(Blaster, CardLocation.Hand);
        Check(Choice(HintMsg.ToGrave, hand, spare, mk3) == mk3, "Send MK-3 from deck before hand resources");
        Check(_ai.OnSelectCard(new[] { hand, spare }, 0, 1, HintMsg.ToGrave, true).Count == 0,
            "Finish optional subgroup without spending Derringer");
        var batch = _ai.OnSelectCard(new[] { spare, mk3, Card(Mk3, CardLocation.Deck), hand,
            Card(Blaster, CardLocation.Deck) }, 1, 5, HintMsg.ToGrave, false);
        Check(batch.Count == 2 && batch.Select(c => c.Id).Distinct().Count() == 2 && !batch.Contains(hand),
            "Batched costs have different names");
        _duel.NegatedChainIndexList.Add(1);
        _duel.SolvingChainIndex = 1;
        _ai.OnChainSolved(1);
        End();
        Check(!_ai.HaveSelectedCards(), "Negated summon leaves no selection behind");
        metal = Place(Metal, CardLocation.MonsterZone);
        ClientCard ally = Place(Mk3, CardLocation.MonsterZone, 1);
        ClientCard hidden = Place(0, CardLocation.SpellZone, 0, 1);
        hidden.Position = (int)CardPosition.FaceDownDefence;
        Check(!_ai.OnSelectEffectYn(metal, Metal * 16 + 1), "Do not fire at a board of only set cards");
        ClientCard enemy = Place(89631139, CardLocation.MonsterZone, 0, 1);
        Check(_ai.OnSelectEffectYn(metal, Metal * 16 + 1), "Trade with a face-up opposing threat");
        Chain(metal, 1);
        Check(Choice(HintMsg.Destroy, ally, metal, enemy) == enemy, "First subgroup pick is the opponent");
        Check(Choice(HintMsg.Destroy, metal, ally) == ally, "Second subgroup pick preserves Metal");
        End();
        ClientCard gray = Place(Gray, CardLocation.Grave);
        Check(_ai.OnSelectEffectYn(gray, Gray * 16 + 1), "Gray can follow Metal from the graveyard");
        Chain(gray, 1);
        _duel.SolvingChainIndex = 1;
        Check(Choice(HintMsg.Destroy, metal, hidden) == hidden, "Gray accepts an unknown opposing card over our ship");
    }

    private static void GustavFinish()
    {
        Start();
        MainPhase main = _duel.MainPhase;
        main.SpecialSummonableCards.Add(Card(56910167, CardLocation.Extra));
        ClientCard first = Place(Derringer, CardLocation.MonsterZone);
        ClientCard second = Place(Derringer, CardLocation.MonsterZone, 1);
        foreach (ClientCard c in new[] { first, second })
        {
            byte[] data = BitConverter.GetBytes((int)Query.Level).Concat(BitConverter.GetBytes(c.Data.Level)).ToArray();
            using (var packet = new BinaryReader(new MemoryStream(data)))
                c.Update(packet, _duel);
        }
        _duel.Fields[1].LifePoints = 2001;
        Check(_ai.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.SpSummon && !_ai.HaveSelectedCards(),
            "Keep both Derringers outside lethal range");
        _duel.Fields[1].LifePoints = 2000;
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon, "Use Gustav for lethal");
        var materials = _ai.OnSelectCard(new[] { first, second }, 2, 2, HintMsg.XyzMaterial, false);
        Check(materials.Contains(first) && materials.Contains(second), "Use both offered level-10 ships");
    }

    private static void TacticalOffers()
    {
        Start();
        ClientCard enemy = Place(89631139, CardLocation.MonsterZone, 0, 1);
        ClientCard raigeki = Place(12580477, CardLocation.Hand);
        ClientCard blaster = Place(Blaster, CardLocation.Hand, 1);
        _duel.MainPhase.SpecialSummonableCards.Add(blaster);
        Check(!_ai.OnSelectEffectYn(raigeki, -1), "Keep a target for Blaster before clearing");
        Check(_ai.OnSelectIdleCmd(_duel.MainPhase).Action == MainPhaseAction.MainAction.SpSummon, "Use Blaster's free summon");
        _duel.MainPhase.SpecialSummonableCards.Clear();
        Place(18616294, CardLocation.MonsterZone, 1, 1);
        Check(_ai.OnSelectEffectYn(raigeki, -1), "Clear after the free summon window");
        ClientCard photon = Place(8165596, CardLocation.MonsterZone);
        Check(!_ai.OnSelectEffectYn(photon, -1), "Photon Lord does not activate on an empty chain");
        Chain(Card(Derringer, CardLocation.MonsterZone, 1, 1), 1);
        Check(_ai.OnSelectEffectYn(photon, -1), "Photon Lord responds to enemy monster effects");
        End();
        ClientCard fortress = Place(95113856, CardLocation.MonsterZone, 1);
        Check(_ai.OnSelectEffectYn(fortress, -1), "Fortress sees a board to banish");
        Chain(fortress, 0);
        Check(_ai.OnSelectOption(new[] { fortress.Id * 16 + 2, fortress.Id * 16 + 1 }) == 1,
            "Choose Fortress field removal with reordered options");
        _duel.SolvingChainIndex = 1;
        Check(Choice(HintMsg.Remove, enemy) == enemy, "Fortress chooses the offered enemy");
        End();
        ClientCard viper = Place(TypeL, CardLocation.MonsterZone, 2);
        Chain(viper, 0);
        Check(_ai.OnSelectOption(new[] { TypeL * 16 + 3, TypeL * 16 + 2 }) == 1, "Launch a ship at Battle Start");
        _duel.SolvingChainIndex = 1;
        Check(Choice(HintMsg.SpSummon, Card(Pathfinder, CardLocation.Hand), blaster) == blaster,
            "Type-L prefers an attacker");
        End();
        Start();
        ClientCard tetran = Place(44954628, CardLocation.Hand);
        ClientCard path = Place(Pathfinder, CardLocation.MonsterZone);
        ClientCard metal = Place(Metal, CardLocation.MonsterZone, 1);
        path.OpParam1 = metal.OpParam1 = 1;
        ClientCard hidden = Place(0, CardLocation.SpellZone, 0, 1);
        hidden.Position = (int)CardPosition.FaceDownDefence;
        _duel.MainPhase.SummonableCards.Add(tetran);
        Check(_ai.OnSelectIdleCmd(_duel.MainPhase).Action == MainPhaseAction.MainAction.Summon, "Tetran can convert an idle Machine into backrow removal");
        Check(_ai.OnSelectTribute(new[] { metal, path }, 1, 1, HintMsg.Tribute, false).Single() == path,
            "Tribute Pathfinder over Metal");
        Chain(Card(tetran.Id, CardLocation.MonsterZone), 3);
        Check(Choice(HintMsg.Destroy, Card(Parade, CardLocation.SpellZone), hidden) == hidden,
            "Tetran removes unknown backrow before our Parade");
    }

    private static void StartersAndResponses()
    {
        Start();
        MainPhase main = _duel.MainPhase;
        main.SummonableCards.Add(Place(75937826, CardLocation.Hand));
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Summon, "MK-2 can start an empty board");
        main.SummonableCards.Clear();
        ClientCard enemy = Place(Derringer, CardLocation.MonsterZone, 0, 1);
        main.SpecialSummonableCards.Add(Place(Mk3, CardLocation.Hand, 1));
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon, "MK-3 uses the empty-board window");
        main.SpecialSummonableCards.Clear();
        ClientCard parade = Place(Parade, CardLocation.Hand, 2);
        Check(_ai.OnSelectEffectYn(parade, -1), "Parade opens the ship search");
        Chain(parade, 0);
        _duel.SolvingChainIndex = 1;
        ClientCard derringer = Card(Derringer, CardLocation.Deck);
        Check(Choice(HintMsg.AddToHand, Card(Metal, CardLocation.Deck), derringer) == derringer,
            "Search Derringer with another ship to reveal");
        End();
        Check(_ai.OnSelectEffectYn(Place(Derringer, CardLocation.Hand, 3), -1), "Derringer can deploy itself");
        Check(_ai.OnSelectEffectYn(Card(73628505, CardLocation.Hand), -1), "Terraforming accesses Zelos");
        ClientCard zelos = Card(Zelos, CardLocation.Hand);
        Check(_ai.OnSelectEffectYn(zelos, -1), "Place the first Zelos");
        Chain(zelos, 0);
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectYesNo(Zelos * 16), "Take the Rush search");
        End();
        Place(Zelos, CardLocation.SpellZone, 5);
        Check(!_ai.OnSelectEffectYn(zelos, -1), "Do not replace an active Zelos");
        _duel.Phase = DuelPhase.BattleStep;
        Check(_ai.OnSelectEffectYn(Card(10642488, CardLocation.Grave), -1), "T301 can launch from the graveyard");
        _duel.Phase = DuelPhase.Main2;
        Place(Parade, CardLocation.SpellZone, 0, 1);
        Place(Rush, CardLocation.SpellZone, 1, 1);
        Check(_ai.OnSelectEffectYn(Card(18144506, CardLocation.Hand), -1), "Duster clears two backrow cards");
        _duel.Player = 1;
        Check(_ai.OnSelectEffectYn(Card(23434538, CardLocation.Hand), -1), "Maxx C responds on the opposing turn");
        Chain(Card(73628505, CardLocation.SpellZone, 2, 1), 0);
        Check(_ai.OnSelectEffectYn(Card(14558127, CardLocation.Hand), -1), "Ash responds to an enemy search");
        End();
        _duel.Player = 0;
        Chain(zelos, 0);
        var ash = Place(14558127, CardLocation.Grave, 0, 1);
        Chain(ash, 0);
        Check(_ai.OnSelectEffectYn(Card(24224830, CardLocation.Hand), -1), "Called by the Grave protects the search");
        Check(Choice(HintMsg.Remove, Card(23434538, CardLocation.Grave, 1, 1), ash) == ash,
            "Called by the Grave targets the responding Ash");
        End();
        _duel.Player = 1;
        Chain(enemy, 1);
        Check(_ai.OnSelectEffectYn(Card(10045474, CardLocation.SpellZone), -1), "Impermanence responds to a monster");
        Check(Choice(HintMsg.Disable, enemy) == enemy, "Impermanence selects the opposing chain source");
    }

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args.Single());
        GrayRoute();
        Interrupted();
        ParadeRoute();
        MetalRoute();
        GustavFinish();
        TacticalOffers();
        StartersAndResponses();
        Console.WriteLine("Passed " + _checks + " B.E.S. synthetic checks");
    }
}
