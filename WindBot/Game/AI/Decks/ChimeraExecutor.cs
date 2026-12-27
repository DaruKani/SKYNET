using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // Big-Winged Berfomet's search
    // locks the Extra Deck to Fusions, so make Lars before tributing a revived Mirror.
    [Deck("Chimera", "AI_Chimera", "Normal")]
    public class ChimeraExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Mirror = 28954097; // Mirror Swordknight
            public const int Gazelle = 23076639; // Gazelle the King of Mythical Claws
            public const int Wing = 55461744; // Big-Winged Berfomet
            public const int Coatl = 92565383; // Cornfield Coatl
            public const int Apprentice = 58143852; // Nightmare Apprentice
            public const int Tao = 34541543; // Master Tao the Chanter
            public const int Abyss = 84478195; // Barrier Statue of the Abyss
            public const int Imp = 61173621; // Edge Imp Chain
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int Fusion = 63136489; // Chimera Fusion
            public const int Patchwork = 34773082; // Frightfur Patchwork
            public const int Poly = 24094653; // Polymerization
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int King = 1769875; // Chimera the King of Phantom Beasts
            public const int Berfomet = 69601012; // Berfomet the Mythical King of Phantom Beasts
            public const int Guardian = 11321089; // Guardian Chimera
            public const int Lars = 35103106; // Evolzar Lars
            public const int IllusionBeast = 38264974; // Chimera the Illusion Beast
            public const int Dragostapelia = 69946549; // Predaplant Dragostapelia

            // Other card references
            public const int FlyingBeast = 4796100; // Chimera the Flying Mythical Beast
        }

        // Activation observations guide subsequent searches. Actual resources and
        // the available summons are always read again, even after a negated link.
        private readonly HashSet<int> _fieldEffects = new HashSet<int>();
        private bool _coatlDiscarded;
        private ChainInfo _materialLink;
        private List<ClientCard> _materials;

        public ChimeraExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Coatl, () => Card.Location != CardLocation.Hand && Respond() && Ready());
            AddExecutor(ExecutorType.Activate, CardId.Mirror, MirrorNegate);
            AddExecutor(ExecutorType.Activate, CardId.Dragostapelia, () => NegateOnField(true));
            AddExecutor(ExecutorType.Activate, CardId.Lars, () => NegateOnField(false));
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () => Ready() && Enemy.GetSpellCount() == 1
                && (Hand(CardId.Gazelle) || Hand(CardId.Mirror) || !DefaultCheckWhetherBotCanSearch()));

            // Chain order for King is Gazelle, Wing/Imp, then King. Berfomet
            // instead starts the chain before Gazelle on the Tao line.
            AddExecutor(ExecutorType.Activate, CardId.Berfomet, () => Card.Location == CardLocation.MonsterZone && Ready()
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck));
            AddExecutor(ExecutorType.Activate, CardId.Gazelle, CanSearch);
            AddExecutor(ExecutorType.Activate, CardId.Wing, WingEffect);
            AddExecutor(ExecutorType.Activate, CardId.Imp, CanSearch);
            AddExecutor(ExecutorType.Activate, CardId.King, () => Card.Location == CardLocation.MonsterZone && Ready());
            AddExecutor(ExecutorType.Activate, CardId.Guardian, () => Ready() && EnemyBoard() && DefaultCheckWhetherBotCanDraw());
            AddExecutor(ExecutorType.Activate, CardId.IllusionBeast, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Tao, () => Ready() && !UnderMaxxC());
            AddExecutor(ExecutorType.Activate, CardId.Apprentice, CanSearch);
            AddExecutor(ExecutorType.Activate, CardId.Fusion, () => Card.Location == CardLocation.Grave && Ready());
            AddExecutor(ExecutorType.Activate, CardId.Coatl, () => Card.Location == CardLocation.Hand && CanSearch());

            AddExecutor(ExecutorType.Summon, CardId.Gazelle, () => !Hand(CardId.Mirror) || !UnderMaxxC() && CanSearch());
            AddExecutor(ExecutorType.Summon, CardId.Mirror);
            AddExecutor(ExecutorType.Activate, CardId.Patchwork, CanSearch);
            AddExecutor(ExecutorType.SpSummon, CardId.Apprentice, SummonApprentice);
            AddExecutor(ExecutorType.SpSummon, CardId.Lars, SummonLars);
            AddExecutor(ExecutorType.Activate, CardId.Mirror, TributeMirror);
            AddExecutor(ExecutorType.Activate, CardId.King, ReviveFromGrave);
            AddExecutor(ExecutorType.Activate, CardId.Berfomet, () => Card.Location == CardLocation.Grave
                && Duel.Player == 1 && Ready() && !Duel.CurrentChain.Any());
            AddExecutor(ExecutorType.Activate, CardId.Fusion, Fuse);
            AddExecutor(ExecutorType.Activate, CardId.Poly, Fuse);

            AddExecutor(ExecutorType.Summon, CardId.Wing, TributeForWing);
            AddExecutor(ExecutorType.Summon, CardId.Abyss, () => !Field(CardId.Abyss) && !Hand(CardId.Fusion));
            AddExecutor(ExecutorType.Summon, CardId.Imp, () => !Hand(CardId.Fusion) && !Hand(CardId.Poly));
            AddExecutor(ExecutorType.MonsterSet, CardId.Tao);
            AddExecutor(ExecutorType.MonsterSet, CardId.Coatl);
            AddExecutor(ExecutorType.SpellSet, CardId.Fusion, () => Bot.GetSpellCountWithoutField() < 5);
            FinishRoutes();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null)
                return;
            if (card.Location == CardLocation.MonsterZone)
                _fieldEffects.Add(card.Id);
            if (card.IsCode(CardId.Coatl) && card.Location == CardLocation.Hand)
                _coatlDiscarded = true;
        }

        public override void OnChainEnd()
        {
            _materialLink = null;
            _materials = null;
            base.OnChainEnd();
        }

        public override void OnNewTurn()
        {
            _fieldEffects.Clear();
            _coatlDiscarded = false;
            _materialLink = null;
            _materials = null;
            base.OnNewTurn();
        }

        private bool CanSearch()
        {
            return Ready() && DefaultCheckWhetherBotCanSearch();
        }

        private bool UnderMaxxC()
        {
            return Duel.Player == 0 && enemyResolvedEffectIdList.Contains(_CardId.MaxxC);
        }

        private bool WingEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return Ready() && !UnderMaxxC();
            return CanSearch();
        }

        private bool MirrorNegate()
        {
            ChainInfo enemy = Duel.CurrentChainInfo.LastOrDefault();
            return Respond() && Ready() && enemy != null && enemy.ActivateLocation == CardLocation.MonsterZone
                && (Card.Location == CardLocation.Grave
                || ActivateDescription == Util.GetStringId(CardId.Mirror, 1));
        }

        private bool NegateOnField(bool monstersOnly)
        {
            ClientCard active = Duel.GetCurrentChainCard();
            return Respond() && Ready() && active.Controller == 1 && active.IsFaceup()
                && !active.IsDisabled() && !active.IsShouldNotBeTarget()
                && (active.Location == CardLocation.MonsterZone
                    || !monstersOnly && active.Location == CardLocation.SpellZone);
        }

        private bool TributeMirror()
        {
            if (Card.Location != CardLocation.MonsterZone || !Ready()
                || ActivateDescription == Util.GetStringId(CardId.Mirror, 1))
                return false;
            if (Duel.CurrentChain.Count != 0)
                return Respond() && Duel.ChainTargets.Contains(Card);
            if (Duel.Player == 1)
                return Bot.HasInDeck(CardId.Wing, CardId.Gazelle, CardId.Coatl);
            if (!DefaultCheckWhetherBotCanSearch() && !Hand(CardId.Fusion) && !Hand(CardId.Poly))
                return false;
            // A free-chain prompt can precede the idle menu for Apprentice or Lars.
            if (CurrentTiming != -1 && Field(CardId.Berfomet) && !UnderMaxxC()
                && (Field(CardId.Apprentice) || Hand(CardId.Apprentice)) && Bot.HasInExtra(CardId.Lars))
                return false;
            return !UnderMaxxC() || !Field(CardId.King) && !Field(CardId.Berfomet);
        }

        private bool TributeForWing()
        {
            // After a stopped Apprentice, trade the lone spent body for a new
            // search. There is only one possible tribute and no queued choice.
            if (!CanSearch() || _fieldEffects.Contains(CardId.Wing) || Bot.GetMonsterCount() != 1
                || !Live(CardId.Gazelle) || !(Live(CardId.Fusion) || Hand(CardId.Poly)))
                return false;
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Apprentice, CardId.Imp, CardId.Tao, CardId.Coatl));
        }

        private bool ReviveFromGrave()
        {
            if (Card.Location != CardLocation.Grave || Duel.Player != 1 || !Ready())
                return false;
            if (Duel.CurrentChain.Count > 0)
                return Respond() && Duel.ChainTargets.Contains(Card);
            // Leave King available until Berfomet sends the Statue. Mirror is
            // LIGHT, so use its tag-out before imposing the DARK summon lock.
            if (Grave(CardId.Abyss))
                return true;
            if (Field(CardId.Wing) && Hand(CardId.Gazelle) && Bot.HasInSpellZone(CardId.Fusion)
                && !_fieldEffects.Contains(CardId.Berfomet) && Bot.HasInDeck(CardId.Abyss) && Bot.HasInExtra(CardId.Berfomet))
                return false;
            return Grave(CardId.Mirror) || Grave(CardId.Wing) || Grave(CardId.Gazelle) || Grave(CardId.Berfomet)
                || Grave(CardId.Apprentice) || Enemy.HasAttackingMonster();
        }

        private bool SummonApprentice()
        {
            if (UnderMaxxC() || Card.Location != CardLocation.Hand)
                return false;
            if (Field(CardId.King) && (Field(CardId.Mirror) || !Hand(CardId.Poly)) && !EnemyBoard())
                return false;
            if (!DefaultCheckWhetherBotCanSearch() && !Field(CardId.Berfomet) && !Hand(CardId.Fusion) && !Hand(CardId.Poly))
                return false;
            if (Field(CardId.Gazelle) && (Hand(CardId.Imp) || Hand(CardId.Wing)) && (Hand(CardId.Fusion) || Hand(CardId.Poly)))
                return false;
            ClientCard discard = Bot.Hand.Where(c => c != Card)
                .OrderBy(DiscardRank).FirstOrDefault();
            if (discard == null || DiscardRank(discard) >= 100)
                return false;
            // The summon procedure discards once, outside any chain.
            AI.SelectCard(discard);
            return true;
        }

        private int DiscardRank(ClientCard card)
        {
            if (card.IsCode(CardId.Patchwork, CardId.Abyss))
                return 0;
            if (card.IsCode(CardId.Imp) && (!Field(CardId.Gazelle) || !Hand(CardId.Poly) && !Hand(CardId.Fusion)))
                return 1;
            if (Bot.Hand.Count(c => c.IsCode(card.Id)) > 1)
                return 2;
            if (card.IsCode(CardId.Tao) && Grave(CardId.Mirror))
                return 3;
            if (card.IsCode(CardId.Fusion, CardId.Mirror, CardId.Gazelle) || card.IsCode(CardId.Poly) && Field(CardId.King))
                return 100;
            if (card.IsCode(CardId.Wing, CardId.Coatl, CardId.Poly))
                return 6;
            return 5;
        }

        private bool SummonLars()
        {
            if (UnderMaxxC() || !Field(CardId.Apprentice) || !Field(CardId.Berfomet))
                return false;
            List<ClientCard> pair = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 6, 2)
                .FirstOrDefault(p => p.Any(c => c.IsCode(CardId.Apprentice)) && p.Any(c => c.IsCode(CardId.Berfomet)));
            if (pair == null)
                return false;
            AI.SelectMaterials(pair);
            return true;
        }

        // A one-step prediction for the current spell. Rebuild at resolution
        // with the actual Extra Deck offer, since a chained removal can change it.
        private sealed class FusionLine
        {
            internal readonly int Result;
            internal readonly ClientCard[] Materials;

            internal FusionLine(int result, params ClientCard[] materials)
            {
                Result = result;
                Materials = materials;
            }
        }

        private static bool Race(ClientCard card, CardRace race)
        {
            int current = card.Race != 0 ? card.Race : card.Data?.Race ?? 0;
            return (current & (int)race) != 0;
        }

        private static bool Dark(ClientCard card)
        {
            int current = card.Attribute != 0 ? card.Attribute : card.Data?.Attribute ?? 0;
            return (current & (int)CardAttribute.Dark) != 0;
        }

        private bool Fuse()
        {
            if (Card.Location == CardLocation.Grave || !Ready())
                return false;
            if (Duel.CurrentChain.Count != 0 && !Respond())
                return false;
            // An optional fast-effect window can occur before the idle menu for
            // the normal summon, Coatl, Patchwork or Lars. Preserve their order.
            if (Duel.Player == 0 && CurrentTiming != -1 && Duel.CurrentChain.Count == 0)
                return false;
            if (Duel.Player == 0 && Respond() && !Duel.ChainTargets.Any(c => c == Card
                || c.Controller == 0 && c.Location == CardLocation.MonsterZone))
                return false;
            return PredictFusion(Card.Id, Bot.ExtraDeck) != null;
        }

        private FusionLine PredictFusion(int spell, IList<ClientCard> extra)
        {
            List<ClientCard> pool = Bot.GetFaceupMonsters().Concat(Bot.Hand.Where(c => c.IsMonster())).ToList();
            bool locked = Field(CardId.Abyss) && Bot.HasInMonstersZone(CardId.Abyss, notDisabled: true, faceUp: true);
            HashSet<int> results = new HashSet<int>(extra.Where(c => c != null && c.Controller == 0
                && (!locked || Dark(c))).Select(c => c.Id));
            foreach (FusionLine line in Routes(pool, spell))
            {
                if (!results.Contains(line.Result) || line.Materials.Any(c => c == null))
                    continue;
                if (spell == CardId.Fusion && !line.Materials.Any(c => Race(c, CardRace.Beast | CardRace.Fiend)))
                    continue;
                return line;
            }
            return null;
        }

        private IEnumerable<FusionLine> Routes(List<ClientCard> pool, int spell)
        {
            ClientCard gazelle = pool.FirstOrDefault(c => c.IsCode(CardId.Gazelle) && Race(c, CardRace.Beast));
            ClientCard wing = pool.FirstOrDefault(c => c.IsCode(CardId.Wing) && Race(c, CardRace.Fiend));
            ClientCard imp = pool.FirstOrDefault(c => c.IsCode(CardId.Imp) && Race(c, CardRace.Fiend));
            ClientCard mirror = pool.FirstOrDefault(c => c.IsCode(CardId.Mirror) && Race(c, CardRace.Illusion));
            ClientCard king = pool.FirstOrDefault(c => c.IsCode(CardId.King) && Race(c, CardRace.Beast));
            ClientCard chimera = pool.FirstOrDefault(c => c.CurrentCode == CardId.FlyingBeast && !c.IsCode(CardId.IllusionBeast));
            ClientCard illusion = pool.FirstOrDefault(c => c != chimera && Race(c, CardRace.Illusion));
            bool canSend = !_fieldEffects.Contains(CardId.Berfomet)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
            bool canRip = !_fieldEffects.Contains(CardId.King);
            int enemyCards = Enemy.GetMonsterCount() + Enemy.GetSpellCount();

            if (Duel.Player == 1 && canSend && Grave(CardId.King) && !Grave(CardId.Abyss) && Bot.HasInDeck(CardId.Abyss))
                yield return new FusionLine(CardId.Berfomet, wing, gazelle);

            if (Duel.Player == 0 && !Field(CardId.King) && !Field(CardId.Berfomet) && canRip)
            {
                if (wing != null && wing.Location == CardLocation.MonsterZone)
                    yield return new FusionLine(CardId.King, wing, gazelle);
                if (UnderMaxxC() && canSend && !Grave(CardId.Mirror))
                    yield return new FusionLine(CardId.Berfomet, gazelle, mirror ?? imp ?? wing ?? illusion);
                yield return new FusionLine(CardId.King, gazelle, imp);
                if (canSend && !UnderMaxxC() && Bot.HasInDeck(CardId.Tao))
                    yield return new FusionLine(CardId.Berfomet, gazelle, mirror);
                yield return new FusionLine(CardId.King, gazelle, wing);
                yield return new FusionLine(CardId.King, gazelle, pool.FirstOrDefault(c => c.IsCode(CardId.Abyss)
                    && c.Location == CardLocation.Hand && Race(c, CardRace.Fiend)));
            }

            if (Duel.Player == 0 && !UnderMaxxC())
            {
                // Patchwork line. Spend Poly here and retain the recovered quick-play.
                if (spell == CardId.Poly && canSend && !Field(CardId.Mirror) && Bot.HasInDeck(CardId.Tao))
                    yield return new FusionLine(CardId.Berfomet, king, mirror);
                if (canRip && !Field(CardId.King))
                    yield return new FusionLine(CardId.King, wing, gazelle);
                if (!Field(CardId.King) && canSend && !Field(CardId.Berfomet))
                {
                    yield return new FusionLine(CardId.Berfomet, gazelle, illusion);
                    yield return new FusionLine(CardId.Berfomet, wing ?? imp, mirror ?? illusion);
                }
                if (Duel.Phase == DuelPhase.Main1 && Duel.Turn > 1 && !Field(CardId.IllusionBeast)
                    && Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack < 3100))
                {
                    ClientCard[] attackers = pool.Where(c => c != chimera && Race(c, CardRace.Illusion))
                        .OrderByDescending(c => c.Location == CardLocation.Hand).Take(3).ToArray();
                    if (attackers.Length > 0)
                        yield return new FusionLine(CardId.IllusionBeast, new[] { chimera }.Concat(attackers).ToArray());
                }
            }

            if (enemyCards > 0 && !_fieldEffects.Contains(CardId.Guardian) && !UnderMaxxC()
                && DefaultCheckWhetherBotCanDraw())
            {
                // Do not count a resolving Normal/Quick-Play spell as a second
                // permanent for Guardian's exact destruction requirement.
                if (Duel.CurrentChain.Any(c => c.Controller == 1 && c.Location == CardLocation.SpellZone
                    && !c.HasType(CardType.Continuous | CardType.Field | CardType.Equip)))
                    enemyCards--;
                if (enemyCards >= 2)
                    foreach (FusionLine line in GuardianLines(pool, 2, spell))
                        yield return line;
                if (enemyCards >= 1)
                    foreach (FusionLine line in GuardianLines(pool, 1, spell))
                        yield return line;
            }
            if (Duel.Player == 1 && canRip && !Field(CardId.King) && !Field(CardId.Berfomet))
                yield return new FusionLine(CardId.King, wing ?? imp, gazelle);
            if (enemyCards > 0 && !Field(CardId.Dragostapelia) && !UnderMaxxC()
                && (Duel.Player == 1 || Duel.Phase == DuelPhase.Main2))
            {
                ClientCard fusion = pool.FirstOrDefault(c => c.IsCode(CardId.King, CardId.Berfomet) && c.HasType(CardType.Fusion));
                ClientCard dark = pool.FirstOrDefault(c => c != fusion && Dark(c) && c.IsCode(CardId.Wing, CardId.Imp, CardId.Apprentice));
                yield return new FusionLine(CardId.Dragostapelia, fusion, dark);
            }
        }

        private static IEnumerable<FusionLine> GuardianLines(List<ClientCard> pool, int onField, int spell)
        {
            // Restrict the choices to the current field and one copy per hand
            // name. Guardian requires three different *current* names.
            List<ClientCard> field = pool.Where(c => c.Location == CardLocation.MonsterZone
                && !c.IsCode(CardId.Abyss, CardId.Lars, CardId.Guardian, CardId.Dragostapelia, CardId.IllusionBeast))
                .OrderByDescending(c => c.IsCode(CardId.Wing, CardId.Gazelle)).ToList();
            List<ClientCard> hand = pool.Where(c => c.Location == CardLocation.Hand)
                .OrderByDescending(c => c.IsCode(CardId.Gazelle, CardId.Wing, CardId.Imp))
                .GroupBy(c => c.CurrentCode).Select(g => g.First()).ToList();
            List<ClientCard> pair = onField == 2 ? field : hand;
            foreach (ClientCard first in onField == 2 ? hand : field)
            {
                for (int i = 0; i < pair.Count; ++i)
                {
                    if (pair[i].CurrentCode == first.CurrentCode)
                        continue;
                    ClientCard third = pair.Skip(i + 1).FirstOrDefault(c => c.CurrentCode != first.CurrentCode
                        && c.CurrentCode != pair[i].CurrentCode && (spell == CardId.Poly || Race(first, CardRace.Beast | CardRace.Fiend)
                            || Race(pair[i], CardRace.Beast | CardRace.Fiend) || Race(c, CardRace.Beast | CardRace.Fiend)));
                    if (third != null)
                        yield return new FusionLine(CardId.Guardian, first, pair[i], third);
                }
            }
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            ChainInfo link = RouteLink();
            if (link == null || max < 1 || min > max)
                return null;
            bool resolving = Duel.GetCurrentSolvingChainInfo() == link;
            if (!resolving)
            {
                if (hint == HintMsg.SpSummon && cards.All(c => c.Location == CardLocation.Grave))
                {
                    if (source == CardId.Tao || source == CardId.Wing)
                        return Prefer(cards, min, max, CardId.Mirror, CardId.Apprentice, CardId.Coatl, CardId.IllusionBeast);
                    if (source == CardId.King)
                        return Prefer(cards, min, max, CardId.Abyss, CardId.Mirror, CardId.Berfomet, CardId.Wing, CardId.Apprentice, CardId.Gazelle);
                }
                if (source == CardId.Berfomet && hint == HintMsg.SpSummon && cards.All(c => c.Location == CardLocation.Removed))
                    return Prefer(cards, min, max, CardId.King, CardId.Mirror, CardId.Coatl, CardId.Apprentice, CardId.Gazelle);
                if (source == CardId.Lars && hint == HintMsg.Disable || source == CardId.Dragostapelia && hint == HintMsg.Faceup)
                {
                    ChainInfo previous = Duel.CurrentChainInfo.Reverse().Skip(1).FirstOrDefault();
                    if (previous != null && previous.ActivatePlayer == 1 && cards.Contains(previous.RelatedCard) && min <= 1)
                        return new[] { previous.RelatedCard };
                    return Threat(cards, min, max);
                }
                return null;
            }

            if (source == CardId.Fusion || source == CardId.Poly)
                return FusionPrompt(link, cards, min, max, hint, cancelable);
            if (source == CardId.Guardian && hint == HintMsg.Destroy)
                return Threat(cards, min, max);
            if (!cards.All(c => c.Controller == 0 && c.Location == CardLocation.Deck))
                return null;
            if (source == CardId.Mirror && hint == HintMsg.SpSummon)
            {
                if (!Hand(CardId.Gazelle) && (Hand(CardId.Wing) || Hand(CardId.Imp)) && (Hand(CardId.Fusion) || Hand(CardId.Poly))
                    && (_fieldEffects.Contains(CardId.Wing) || !DefaultCheckWhetherBotCanSearch()))
                    return Prefer(cards, min, max, CardId.Gazelle, CardId.Wing, CardId.Coatl);
                return Prefer(cards, min, max, CardId.Wing, CardId.Gazelle, CardId.Coatl);
            }
            if (source == CardId.Berfomet && hint == HintMsg.ToGrave)
            {
                if (Duel.Player == 1 && Grave(CardId.King) && !Grave(CardId.Abyss))
                    return Prefer(cards, min, max, CardId.Abyss, CardId.Mirror, CardId.Coatl);
                if (Grave(CardId.Mirror) && !UnderMaxxC() && !Field(CardId.Mirror) && Duel.Player == 0)
                    return Prefer(cards, min, max, CardId.Tao, CardId.Coatl, CardId.Abyss);
                return Grave(CardId.Mirror) ? Prefer(cards, min, max, CardId.Coatl, CardId.Abyss, CardId.Tao)
                    : Prefer(cards, min, max, CardId.Mirror, CardId.Coatl, CardId.Abyss);
            }
            if (hint != HintMsg.AddToHand)
                return null;
            switch (source)
            {
                case CardId.Wing:
                    // SelectSubGroup may offer 1..2 together or repeat with
                    // min=0 after one pick. Always take both different names.
                    List<ClientCard> pair = cards.Where(c => c.IsCode(CardId.Gazelle, CardId.Fusion))
                        .GroupBy(c => c.Id).Select(g => g.First())
                        .OrderByDescending(c => c.IsCode(Hand(CardId.Fusion) ? CardId.Gazelle : CardId.Fusion)).Take(max).ToList();
                    return pair.Count > 0 && pair.Count >= min ? pair : null;
                case CardId.Gazelle:
                    if (link.ActivateLocation != CardLocation.Grave)
                        return Hand(CardId.Fusion) && !Hand(CardId.Wing) ? Prefer(cards, min, max, CardId.Wing, CardId.Fusion)
                            : Prefer(cards, min, max, CardId.Fusion, CardId.Wing);
                    if (Duel.Player == 1)
                        return Prefer(cards, min, max, CardId.Mirror, CardId.Apprentice, CardId.Coatl);
                    if (!UnderMaxxC() && !_fieldEffects.Contains(CardId.Apprentice) && !Hand(CardId.Apprentice)
                        && (Field(CardId.Berfomet) || Field(CardId.King) && !Field(CardId.Mirror) && (Hand(CardId.Poly) || Hand(CardId.Patchwork))))
                        return Prefer(cards, min, max, CardId.Apprentice, CardId.Coatl, CardId.Mirror);
                    return IllusionSearch(cards, min, max);
                case CardId.Apprentice:
                    return IllusionSearch(cards, min, max);
                case CardId.Coatl:
                    if (UnderMaxxC() && (Field(CardId.King) || Field(CardId.Berfomet)))
                        return Prefer(cards, min, max, CardId.Gazelle, CardId.Mirror, CardId.Wing);
                    if (!Hand(CardId.Gazelle) && !Field(CardId.Gazelle) && !Field(CardId.King) && !Field(CardId.Berfomet)
                        && (Hand(CardId.Mirror) || Hand(CardId.Imp) || Hand(CardId.Patchwork)))
                        return Prefer(cards, min, max, CardId.Gazelle, CardId.Mirror, CardId.Wing);
                    if (Field(CardId.Gazelle) && !Hand(CardId.Fusion) && Hand(CardId.Poly) && !Hand(CardId.Imp))
                        return Prefer(cards, min, max, CardId.Wing, CardId.Mirror, CardId.Gazelle);
                    return Prefer(cards, min, max, CardId.Mirror, CardId.Gazelle, CardId.Wing);
                case CardId.Patchwork:
                    return Prefer(cards, min, max, CardId.Poly, CardId.Imp);
                case CardId.Imp:
                    return Prefer(cards, min, max, CardId.Patchwork, CardId.Imp);
            }
            return null;
        }

        private IList<ClientCard> IllusionSearch(IList<ClientCard> cards, int min, int max)
        {
            if (!_coatlDiscarded && !Hand(CardId.Coatl) && !Grave(CardId.Coatl))
                return Prefer(cards, min, max, CardId.Coatl, CardId.Mirror, CardId.Apprentice);
            return Prefer(cards, min, max, CardId.Mirror, CardId.Apprentice, CardId.Coatl);
        }

        private IList<ClientCard> FusionPrompt(ChainInfo link, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (hint == HintMsg.SpSummon && min <= 1 && cards.All(c => c.Location == CardLocation.Extra))
            {
                FusionLine line = PredictFusion(link.ActivateId, cards);
                _materialLink = link;
                _materials = line == null ? null : line.Materials.ToList();
                if (line != null)
                    return Prefer(cards, min, max, line.Result);
                // The original pair was interrupted. Only rank actual legal
                // alternatives and let the core constrain the remaining picks.
                return Prefer(cards, min, max, CardId.King, CardId.Berfomet, CardId.Guardian, CardId.Dragostapelia, CardId.IllusionBeast);
            }
            if (hint != HintMsg.FusionMaterial || _materialLink != link || _materials == null)
                return null;
            List<ClientCard> selected = _materials.Where(cards.Contains).Distinct().Take(max).ToList();
            if (selected.Count == 0 && cancelable && min == 0)
                return selected;
            if (selected.Count == 0 || selected.Count < min)
                return null;
            _materials.RemoveAll(selected.Contains);
            return selected;
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Fusion) && link.ActivateLocation == CardLocation.Grave)
            {
                int recover = options.IndexOf(Util.GetStringId(CardId.Fusion, 2));
                if (recover >= 0)
                    return recover;
            }
            return base.OnSelectOption(options);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == CardId.Wing || cardId == CardId.Abyss || Duel.Player == 1 && cardId == CardId.Mirror)
                && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            return attackers.FirstOrDefault(c => c.IsCode(CardId.IllusionBeast) && !c.IsDisabled())
                ?? base.OnSelectAttacker(attackers, defenders);
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (attacker.IsCode(CardId.IllusionBeast) && !attacker.IsDisabled())
            {
                // The first hit leaves the target at 0 ATK for the repeat attacks.
                return base.OnSelectAttackTarget(attacker, defenders.OrderByDescending(c => c.IsAttack())
                    .ThenBy(c => c.IsFaceup() ? c.Attack : int.MaxValue).ToList());
            }
            return base.OnSelectAttackTarget(attacker, defenders);
        }
    }
}
