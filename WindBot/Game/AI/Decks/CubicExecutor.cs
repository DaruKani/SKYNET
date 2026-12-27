using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Cubic", "AI_Cubic")]
    public class CubicExecutor : RouteExecutor
    {
        protected const int Duza = 20137754;
        protected const int Pritima = 65506471;
        protected const int Vijam = 15610297;
        protected const int Karma = 9659580;
        protected const int Dharma = 1218214;
        protected const int Bodhi = 68272637;
        protected const int Dimension = 31878592;
        protected const int Unification = 34325937;
        protected const int Causality = 38606913;
        protected const int Alditia = 92990170;
        protected const int Vagrada = 28395288;
        protected const int Infinity = 5383983;
        private const int Goods = 35726888;
        private const int SuperPoly = 48130397;
        private const int Mudragon = 54757758;
        private const int Garura = 11765832;
        private const int Wingman = 13243124;
        private const int LittleKnight = 29301450;
        private const int Exciton = 46772449;
        private const int Zeus = 90448279;
        private const int Typhon = 93039339;

        private readonly HashSet<ClientCard> _counterTargets = new HashSet<ClientCard>();
        private bool _alditiaUsed;
        private bool _vagradaUsed;
        private bool _pritimaSearched;
        private bool _dimensionUsed;
        private int _polyFusion;
        private List<ClientCard> _polyMaterials;

        public CubicExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, 59438930, DefaultGhostOgreAndSnowRabbit);
            AddExecutor(ExecutorType.Activate, 42141493, () => Ready() && Duel.Player == 1 && Bot.GetFieldCount() == 0);
            AddExecutor(ExecutorType.Activate, 94145021, () => Ready() && Duel.Player == 1);
            AddExecutor(ExecutorType.Activate, Infinity, UseInfinity);
            AddExecutor(ExecutorType.Activate, Causality, UseCausality);
            AddExecutor(ExecutorType.Activate, SuperPoly, UseSuperPoly);
            AddExecutor(ExecutorType.Activate, Garura, () => Ready() && Card.Location == CardLocation.Grave && Bot.Deck.Count > 1);
            AddExecutor(ExecutorType.Activate, Wingman, () => Ready() && (Effect(Wingman, 0) || FusionGoal() != 0));

            // Put Bodhi below Duza in the trigger chain so the sends resolve
            // before a Fusion. A completed boss never counts as a spare body.
            AddExecutor(ExecutorType.Activate, Bodhi, () => Ready() && Card.Location == CardLocation.SpellZone
                && (Effect(Bodhi, 2) || OptionalTrigger()) && FusionGoal() != 0);
            AddExecutor(ExecutorType.Activate, Duza, () => Ready() && ((Effect(Duza, 0) || OptionalTrigger())
                    && ShouldSendWithDuza()
                || Effect(Duza, 1) && Bot.BattlingMonster == Card));
            AddExecutor(ExecutorType.Activate, Unification, () => Ready() &&
                (Card.Location == CardLocation.Grave ? !HoldFusions() : FusionGoal() != 0));
            AddExecutor(ExecutorType.Activate, Pritima, () => Ready() && Card.Location == CardLocation.MonsterZone
                && ((Effect(Pritima, 1) || OptionalTrigger()) && DefaultCheckWhetherBotCanSearch() && Bot.Hand.Count > 0
                    || Effect(Pritima, 2) && FusionGoal() != 0));
            AddExecutor(ExecutorType.Activate, Dimension, () => Ready() && !Field(Dimension) && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Summon, Duza, () => Bot.HasInDeck(Karma, Unification, Dharma, Vijam));
            AddExecutor(ExecutorType.Activate, Goods, () => Ready() && Bot.HasInDeck(Karma, Unification, Dharma));
            AddExecutor(ExecutorType.Activate, Karma, () => Ready() && Card.Location == CardLocation.Grave && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Bodhi, () => Ready() && !Field(Bodhi)
                && !Effect(Bodhi, 1) && !Effect(Bodhi, 2) && !DelayBodhi());
            AddExecutor(ExecutorType.SpSummon, Alditia, ContactFusion);
            AddExecutor(ExecutorType.Activate, Alditia, () => Recycle(2));
            AddExecutor(ExecutorType.Activate, Vagrada, () => Recycle(3));
            AddExecutor(ExecutorType.Activate, Pritima, () => Ready() && Card.Location == CardLocation.Hand
                && (Bot.Hand.Count > 1 || Field(Bodhi) && Bodies().Count >= 3));
            AddExecutor(ExecutorType.Activate, Dimension, () => Ready() && Effect(Dimension, 2)
                && (Hand(Duza) || Hand(Pritima) || Hand(Vijam) && Field(Bodhi) && Bodies().Count >= 3));
            AddExecutor(ExecutorType.Activate, Dharma, () => Ready() && Card.Location == CardLocation.Grave
                && (Grave(Duza) || Grave(Vijam) || Grave(Pritima)));
            AddExecutor(ExecutorType.Activate, Vijam, () => Ready() && (Card.Location == CardLocation.SpellZone
                || Enemy.BattlingMonster != null && !Enemy.BattlingMonster.IsDisabled()));
            AddExecutor(ExecutorType.Activate, Bodhi, () => Ready() && Effect(Bodhi, 1)
                && Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled()) && Bot.Hand.Any(c => DiscardCost(c) < 5));
            AddExecutor(ExecutorType.Activate, Karma, () => Ready() && Card.Location != CardLocation.Grave
                && (Field(Infinity) || Field(Vagrada) || Duel.Turn > 1 && Field(Duza)) && Live(Vijam));
            AddExecutor(ExecutorType.Activate, Dharma, () => Ready() && Card.Location != CardLocation.Grave
                && Bot.Hand.Any(c => c.IsCode(Karma, Unification)) && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Mudragon, ProtectCubic);
            AddExecutor(ExecutorType.SpSummon, Exciton, () => !HasBoss() && DefaultEvilswarmExcitonKnightSummon()
                && Pair(4, Duza, Pritima));
            AddExecutor(ExecutorType.Activate, Exciton, () => Ready() && !HasBoss() && DefaultEvilswarmExcitonKnightEffect());
            AddExecutor(ExecutorType.SpSummon, Zeus, () => !HasBoss() && (Field(Exciton) || Field(Typhon)));
            AddExecutor(ExecutorType.Activate, Zeus, () => Ready() && (Effect(Zeus, 2) || !HasBoss() && Enemy.GetFieldCount() > Bot.GetFieldCount()));
            AddExecutor(ExecutorType.SpSummon, Typhon, () => !HasBoss() && !Field(Bodhi)
                && Enemy.GetFaceupMonsters().Any(c => c.Attack >= 2900) && Bot.GetMonsterCount() == 1);
            AddExecutor(ExecutorType.Activate, Typhon, () => Ready() && Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.SpSummon, LittleKnight, LinkKnight);
            AddExecutor(ExecutorType.Activate, LittleKnight, () => Ready() &&
                (Effect(LittleKnight, 0) ? EnemyBoard() : Respond() && Enemy.GetFaceupMonsters().Any()));
            AddExecutor(ExecutorType.Summon, Vijam, () => !Bot.GetFaceupMonsters().Any() && !Field(Dimension));
            AddExecutor(ExecutorType.SpellSet, Causality, DefaultSpellSet);
            FinishRoutes();
        }

        private bool Effect(int id, int offset)
        {
            return ActivateDescription == Util.GetStringId(id, offset);
        }

        private bool OptionalTrigger()
        {
            // Some hosts give a generic yes/no prompt for a lone trigger.
            // An unlabelled free-chain offer is not a summon trigger.
            return AI.SelectingEffectYn && ActivateDescription == -1;
        }

        private bool HasBoss()
        {
            return Field(Alditia) || Field(Vagrada) || Field(Infinity);
        }

        protected virtual bool DelayBodhi()
        {
            return false;
        }

        protected virtual bool ShouldSendWithDuza()
        {
            return Bot.HasInDeck(Karma, Dharma, Vijam, Unification);
        }

        private bool CanFinishWithDharma()
        {
            return Field(Infinity) && Grave(Dharma) && Grave(Duza) && Hand(Vijam)
                && !Hand(Duza) && !Field(Duza) && Duel.Player == 0;
        }

        protected List<ClientCard> Bodies()
        {
            return Bot.GetFaceupMonsters().Concat(Bot.Hand).Where(c => c.IsCode(Vijam, Duza, Pritima)).ToList();
        }

        private bool UseInfinity()
        {
            if (Effect(Infinity, 2) || Card.Location != CardLocation.MonsterZone)
                return Grave(Vijam);
            return Ready() && EnemyBoard() && (Duel.Player == 0 || Enemy.GetMonsterCount() != 0 || Respond());
        }

        private bool UseCausality()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Bot.BattlingMonster != null || Field(Infinity) && EnemyBoard() && !Bot.Banished.Any();
            return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled())
                && (Respond() || Duel.Player == 0 || Enemy.GetMonsterCount() >= 2 || Enemy.BattlingMonster != null);
        }

        private bool Recycle(int count)
        {
            if (!Ready() || Bot.Graveyard.Count(c => c.IsCode(Vijam, Duza, Pritima) && c.IsCanRevive()) < count)
                return false;
            if (Duel.Player == 0 && Field(Bodhi) && enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                && !EnemyBoard())
                return false;
            if (Duel.Player == 1)
                return Util.IsChainTarget(Card) || Field(Bodhi) && (Respond() || Enemy.GetMonsterCount() > 0)
                    && !Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(Alditia, Vagrada, Bodhi));
            if (Duel.CurrentChain.Count != 0 || !DefaultCheckWhetherBotCanSearch())
                return false;
            if (count == 3 && Field(Infinity) && Grave(Karma) && !Hand(Vijam) && Bot.HasInDeck(Vijam))
                return false;
            return count == 2 ? !Field(Infinity) || Field(Bodhi) : Field(Bodhi) || Hand(Bodhi);
        }

        // Preserve the second Alditia and loaded graveyard under a resolved
        // draw effect. Bodhi and the revival become live again on their turn.
        protected bool HoldFusions()
        {
            return Duel.Player == 0 && !EnemyBoard()
                && (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)
                    || enemyResolvedEffectIdList.Contains(_CardId.MaxxC));
        }

        private bool ContactFusion()
        {
            var bodies = Bodies();
            var seed = bodies.FirstOrDefault(c => c.IsCode(Vijam));
            var other = bodies.Where(c => c != seed).OrderByDescending(c => c.IsCode(Duza))
                .ThenByDescending(c => c.IsCode(Vijam)).FirstOrDefault();
            if (seed == null || other == null || Field(Alditia) || CanFinishWithDharma())
                return false;
            // Do not immediately turn the revived Duza and Vijam back into
            // Alditia. Pritima or Dimension will trigger the next Bodhi Fusion.
            if (_alditiaUsed && !_vagradaUsed && !Field(Infinity) && !HoldFusions()
                && (Hand(Pritima) || Hand(Duza) && !_dimensionUsed && Field(Dimension) || Field(Vagrada)))
                return false;
            if (!_alditiaUsed && !DefaultCheckWhetherBotCanSearch() && !Grave(Vijam) && !Field(Duza))
                return false;
            AI.SelectMaterials(new List<ClientCard> { seed, other });
            return true;
        }

        // Score only immediately feasible summons. Recompute from the live hand
        // after every link, including a failed mill or the loss of a monster.
        protected virtual int FusionGoal()
        {
            if (HoldFusions() || CanFinishWithDharma())
                return 0;
            var bodies = Bodies();
            if (bodies.Count >= 3 && !Field(Infinity) && !Field(Vagrada) && !_vagradaUsed && Bot.HasInExtra(Vagrada)
                && DefaultCheckWhetherBotCanSearch())
                return Vagrada;
            if (bodies.Count >= 4 && Bot.HasInExtra(Infinity))
                return Infinity;
            if (bodies.Count >= 3 && !Field(Vagrada) && Bot.HasInExtra(Vagrada))
                return Vagrada;
            // Alditia uses its own procedure. A two-body hand cannot pay
            // for a Bodhi Fusion without sacrificing a completed boss.
            return 0;
        }

        protected virtual int[] MillOrder()
        {
            if (!_alditiaUsed && !Bodies().Any(c => c.IsCode(Vijam)))
                return new[] { Karma, Unification, Dharma, Vijam };
            if (_alditiaUsed && !Field(Bodhi) && !Hand(Bodhi) && !_pritimaSearched)
                return new[] { Karma, Unification, Dharma, Vijam };
            if (!Grave(Unification) && (Field(Bodhi) || Hand(Bodhi)) && !Field(Infinity))
                return new[] { Unification, Karma, Dharma, Vijam };
            if (Field(Vagrada) || _vagradaUsed || Field(Infinity))
            {
                if (!Hand(Vijam) && !Grave(Karma) && DefaultCheckWhetherBotCanSearch())
                    return new[] { Karma, Dharma, Vijam, Unification };
                return new[] { Dharma, Vijam, Karma, Unification };
            }
            return new[] { Karma, Dharma, Unification, Vijam };
        }

        protected virtual int[] SearchOrder()
        {
            if (Field(Infinity) && !Hand(Vijam))
                return new[] { Vijam, Duza, Pritima };
            if (!Field(Duza) && !Hand(Duza) && !_alditiaUsed && !Field(Alditia))
                return new[] { Duza, Vijam, Pritima };
            if (!_alditiaUsed && !Hand(Vijam) && !Field(Vijam))
                return new[] { Vijam, Duza, Pritima };
            if (!_pritimaSearched && !Field(Pritima) && !Hand(Pritima) && (!Field(Bodhi) || !Field(Dimension)))
                return new[] { Pritima, Duza, Vijam };
            if (Field(Dimension) && !_dimensionUsed && !Hand(Duza))
                return new[] { Duza, Vijam, Pritima };
            return new[] { Vijam, Duza, Pritima };
        }

        protected virtual int[] RevivalOrder()
        {
            return new[] { Duza, Vijam, Pritima };
        }

        protected virtual int[] RecoverySearch(int source)
        {
            // With Bodhi already live, put a third material into the hand
            // before the revival trigger. Duza can then mill Unification.
            if (source == Alditia && HoldFusions() && Field(Bodhi))
                return new[] { Causality, Pritima, Duza, Vijam };
            if (source == Alditia && Field(Bodhi) && Bodies().Count < 3)
                return new[] { Pritima, Duza, Vijam, Causality };
            if (source == Alditia && !_pritimaSearched && !Field(Bodhi) && !Hand(Bodhi))
                return new[] { Karma, Bodhi, Dimension, Causality };
            if (source == Alditia && !Field(Bodhi) && !Hand(Bodhi))
                return new[] { Bodhi, Causality, Dimension, Karma };
            if (source == Vagrada && Bodies().Count < 4 && !Field(Infinity))
                return new[] { Vijam, Duza, Pritima, Causality };
            if (!Hand(Causality) && !Bot.HasInSpellZone(Causality))
                return new[] { Causality, Vijam, Karma, Duza };
            return new[] { Vijam, Duza, Pritima, Karma };
        }

        protected virtual int DiscardCost(ClientCard c)
        {
            if (c.IsCode(Karma, Unification, Dharma))
                return 0;
            if (c.IsCode(Bodhi, Dimension) && Field(c.Id) || Bot.Hand.Count(h => h.IsCode(c.Id)) > 1)
                return 1;
            if (c.IsCode(42141493, 94145021, Goods, 73628505))
                return 2;
            if (c.IsCode(Vijam, Pritima, Duza, Dimension, Bodhi, Causality))
                return 6;
            return 3;
        }

        private IList<ClientCard> SelectSpells(IList<ClientCard> cards, int min, int max)
        {
            var names = new[] { Bodhi, Dimension, Causality, Karma, Unification, Dharma };
            var result = new List<ClientCard>();
            foreach (int id in names)
            {
                if (result.Count >= max)
                    break;
                var pick = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(id));
                if (pick != null && !Hand(id) && !Bot.HasInSpellZone(id))
                    result.Add(pick);
            }
            return result.Count >= Math.Max(1, min) ? result : Prefer(cards, min, max, names);
        }

        // Recreate the pair from face-up monsters and offered targets only.
        // Never pay Super Polymerization solely for a pair of our own monsters.
        private int PairFusion(ClientCard a, ClientCard b)
        {
            if (a == b || a.Attribute == 0 || b.Attribute == 0 || a.Race == 0 || b.Race == 0)
                return 0;
            bool sameType = (a.Race & b.Race) != 0;
            bool sameAttribute = (a.Attribute & b.Attribute) != 0;
            if (sameType && sameAttribute && a.CurrentCode != b.CurrentCode)
                return Garura;
            if (!sameType && sameAttribute)
                return Mudragon;
            return sameType && !sameAttribute ? Wingman : 0;
        }

        private List<ClientCard> EnemyPair(int fusion)
        {
            var targets = Enemy.GetFaceupMonsters().OrderByDescending(c => c.Attack).ToList();
            foreach (ClientCard a in targets)
            {
                var b = targets.FirstOrDefault(c => PairFusion(a, c) == fusion);
                if (b != null)
                    return new List<ClientCard> { a, b };
            }
            return null;
        }

        private bool UseSuperPoly()
        {
            if (!Ready() || !Bot.Hand.Any(c => c != Card) || Enemy.GetFaceupMonsters().Count < 2)
                return false;
            return new[] { Garura, Mudragon, Wingman }.Any(id => Bot.HasInExtra(id) && EnemyPair(id) != null);
        }

        private bool ProtectCubic()
        {
            if (!Ready() || Duel.Player != 1 || Duel.CurrentChain.Count != 0)
                return false;
            var target = Bot.GetFaceupMonsters().Where(c => c.IsCode(Infinity, Alditia, Vagrada, Duza)
                && c.Attribute != Card.Attribute && c.Attribute != 0).OrderByDescending(c => c.Attack).FirstOrDefault();
            if (target == null)
                return false;
            AI.SelectAttribute((CardAttribute)target.Attribute);
            return true;
        }

        private bool LinkKnight()
        {
            if (HasBoss() || !EnemyBoard() || Field(Bodhi))
                return false;
            var materials = Bot.GetFaceupMonsters().Where(c => c.HasType(CardType.Effect))
                .OrderByDescending(c => c.IsCode(Garura, Mudragon, Wingman, Exciton))
                .ThenBy(c => c.Attack).Take(2).ToList();
            if (materials.Count < 2 || !materials[0].IsCode(Garura, Mudragon, Wingman, Exciton)
                || !Util.CanMakeLinkRating(materials, 2))
                return false;
            AI.SelectMaterials(materials);
            return true;
        }

        private IList<ClientCard> SpreadCounters(IList<ClientCard> cards, int min, int max)
        {
            var targets = cards.Where(c => c.Controller == 1 && c.IsFaceup()).Distinct()
                .OrderBy(c => _counterTargets.Contains(c) || c.IsDisabled())
                .ThenByDescending(c => Duel.CurrentChain.Contains(c)).ThenByDescending(c => c.Attack)
                .Take(Math.Max(1, min)).ToList();
            if (targets.Count < Math.Max(1, min) || targets.Count > max)
                return null;
            foreach (var target in targets)
                _counterTargets.Add(target);
            return targets;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards, int min,
            int max, int hint, bool cancelable)
        {
            if (max < Math.Max(1, min) || cards.Count < Math.Max(1, min))
                return null;
            if ((source == SuperPoly || source == Pritima || source == Bodhi || source == Dharma)
                && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                && hint != HintMsg.FusionMaterial && hint != HintMsg.SpSummon)
            {
                var picks = cards.Distinct().OrderBy(DiscardCost).Take(Math.Max(min, 1)).ToList();
                return picks.Count >= min && picks.Count <= max ? picks : null;
            }

            if (source == SuperPoly)
            {
                if (hint == HintMsg.SpSummon)
                {
                    foreach (var fusion in cards.Where(c => c.Controller == 0 && c.IsCode(Garura, Wingman, Mudragon)))
                    {
                        var pair = EnemyPair(fusion.Id);
                        if (pair == null)
                            continue;
                        _polyMaterials = pair;
                        _polyFusion = fusion.Id;
                        return min <= 1 ? new List<ClientCard> { fusion } : null;
                    }
                }
                if (hint == HintMsg.FusionMaterial && _polyFusion != 0 && _polyMaterials != null)
                {
                    var pair = _polyMaterials.Where(cards.Contains).Take(max).ToList();
                    if (pair.Count >= Math.Max(1, min))
                        return pair;
                    return Threat(cards, min, max);
                }
            }

            if (source == Bodhi || source == Pritima || source == Unification || source == Wingman)
            {
                if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Extra))
                    return Prefer(cards, min, max, FusionGoal(), Infinity, Vagrada, Alditia);
                if (hint == HintMsg.FusionMaterial)
                {
                    // The procedure asks for one material at a time. Save the
                    // final hand-held Vijam for Alditia after Dharma resolves.
                    var field = cards.Where(c => c.Location == CardLocation.MonsterZone).ToList();
                    return Prefer(field, min, max, Vijam, Duza, Pritima)
                        ?? Prefer(cards, min, max, Vijam, Duza, Pritima, Alditia, Vagrada, Infinity);
                }
            }

            switch (source)
            {
                case Pritima:
                    if (hint == HintMsg.AddToHand)
                        return SelectSpells(cards, min, Math.Min(2, max));
                    break;
                case Dimension:
                    return hint == HintMsg.SpSummon ? Prefer(cards, min, max, Duza, Pritima, Vijam)
                        : Prefer(cards, min, max, SearchOrder());
                case Karma:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, SearchOrder());
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, Math.Max(min, Math.Min(cards.Count, max)), max, Vijam);
                    return Prefer(cards, min, max, Infinity, Vagrada, Alditia, Duza, Pritima);
                case Dharma:
                    return Prefer(cards, min, max, Hand(Vijam) || !Hand(Duza) ? Duza : Vijam, Vijam, Pritima);
                case Bodhi:
                case Duza:
                case Goods:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, MillOrder());
                    if (hint == HintMsg.Counter)
                        return SpreadCounters(cards, min, max);
                    break;
                case Unification:
                    if (hint == HintMsg.SpSummon)
                    {
                        var fromDeck = cards.Where(c => c.Location == CardLocation.Deck).ToList();
                        return Prefer(fromDeck, min, max, RevivalOrder()) ?? Prefer(cards, min, max, RevivalOrder());
                    }
                    break;
                case Alditia:
                case Vagrada:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Duza, Vijam, Pritima);
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, RecoverySearch(source));
                    break;
                case Infinity:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, Math.Max(min, Math.Min(cards.Count, max)), max, Vijam);
                    return Threat(cards, min, max);
                case Causality:
                    if (hint == HintMsg.Counter)
                        return SpreadCounters(cards, min, max);
                    return Prefer(cards, min, max, Infinity, Vagrada, Alditia, Duza, Pritima);
                case Wingman:
                    return Prefer(cards, min, max, Duza, Pritima, Vijam);
                case LittleKnight:
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, LittleKnight, Duza, Vijam);
                case Typhon:
                    if (hint == HintMsg.ReturnToHand)
                        return Threat(cards, min, max);
                    break;
                case Zeus:
                    if (hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, Garura, Karma, Unification);
                    break;
            }
            return null;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Dimension, 4))
                return DefaultCheckWhetherBotCanSearch();
            if (desc == Util.GetStringId(Bodhi, 3))
                return Bot.HasInDeck(Karma, Unification, Dharma, Vijam);
            if (desc == Util.GetStringId(Karma, 0))
                return Field(Infinity) || Field(Vagrada) || Field(Duza);
            if (desc == Util.GetStringId(Wingman, 2))
                return Hand(Duza) || Hand(Pritima) || Hand(Vijam);
            return base.OnSelectYesNo(desc);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player == 0 && card != null)
            {
                _alditiaUsed |= card.IsCode(Alditia);
                _vagradaUsed |= card.IsCode(Vagrada);
                _pritimaSearched |= card.IsCode(Pritima) && card.Location == CardLocation.MonsterZone;
            }
        }

        public override void OnChainSolved(int chainIndex)
        {
            var link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Dimension)
                && link.ActivateDescription == Util.GetStringId(Dimension, 2))
                _dimensionUsed = true;
            base.OnChainSolved(chainIndex);
        }

        private void ClearTargets()
        {
            _polyMaterials = null;
            _polyFusion = 0;
            _counterTargets.Clear();
        }

        public override void OnChainEnd()
        {
            ClearTargets();
            base.OnChainEnd();
        }

        public override void OnNewTurn()
        {
            _alditiaUsed = _vagradaUsed = _pritimaSearched = _dimensionUsed = false;
            ClearTargets();
            base.OnNewTurn();
        }
    }
}
