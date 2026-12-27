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
        private const int Mirror = 28954097;
        private const int Gazelle = 23076639;
        private const int Wing = 55461744;
        private const int Coatl = 92565383;
        private const int Apprentice = 58143852;
        private const int Tao = 34541543;
        private const int Abyss = 84478195;
        private const int Imp = 61173621;
        private const int Fusion = 63136489;
        private const int Patchwork = 34773082;
        private const int Poly = 24094653;
        private const int King = 1769875;
        private const int Berfomet = 69601012;
        private const int Guardian = 11321089;
        private const int Lars = 35103106;
        private const int IllusionBeast = 38264974;
        private const int Dragostapelia = 69946549;
        private const int FlyingBeast = 4796100;

        // Activation observations guide subsequent searches. Actual resources and
        // the available summons are always read again, even after a negated link.
        private readonly HashSet<int> _fieldEffects = new HashSet<int>();
        private bool _coatlDiscarded;
        private ChainInfo _materialLink;
        private List<ClientCard> _materials;

        public ChimeraExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Coatl, () => Card.Location != CardLocation.Hand && Respond() && Ready());
            AddExecutor(ExecutorType.Activate, Mirror, MirrorNegate);
            AddExecutor(ExecutorType.Activate, Dragostapelia, () => NegateOnField(true));
            AddExecutor(ExecutorType.Activate, Lars, () => NegateOnField(false));
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, () => Ready() && Enemy.GetSpellCount() == 1
                && (Hand(Gazelle) || Hand(Mirror) || !DefaultCheckWhetherBotCanSearch()));

            // Chain order for King is Gazelle, Wing/Imp, then King. Berfomet
            // instead starts the chain before Gazelle on the Tao line.
            AddExecutor(ExecutorType.Activate, Berfomet, () => Card.Location == CardLocation.MonsterZone && Ready()
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck));
            AddExecutor(ExecutorType.Activate, Gazelle, CanSearch);
            AddExecutor(ExecutorType.Activate, Wing, WingEffect);
            AddExecutor(ExecutorType.Activate, Imp, CanSearch);
            AddExecutor(ExecutorType.Activate, King, () => Card.Location == CardLocation.MonsterZone && Ready());
            AddExecutor(ExecutorType.Activate, Guardian, () => Ready() && EnemyBoard() && DefaultCheckWhetherBotCanDraw());
            AddExecutor(ExecutorType.Activate, IllusionBeast, Ready);
            AddExecutor(ExecutorType.Activate, Tao, () => Ready() && !UnderMaxxC());
            AddExecutor(ExecutorType.Activate, Apprentice, CanSearch);
            AddExecutor(ExecutorType.Activate, Fusion, () => Card.Location == CardLocation.Grave && Ready());
            AddExecutor(ExecutorType.Activate, Coatl, () => Card.Location == CardLocation.Hand && CanSearch());

            AddExecutor(ExecutorType.Summon, Gazelle, () => !Hand(Mirror) || !UnderMaxxC() && CanSearch());
            AddExecutor(ExecutorType.Summon, Mirror);
            AddExecutor(ExecutorType.Activate, Patchwork, CanSearch);
            AddExecutor(ExecutorType.SpSummon, Apprentice, SummonApprentice);
            AddExecutor(ExecutorType.SpSummon, Lars, SummonLars);
            AddExecutor(ExecutorType.Activate, Mirror, TributeMirror);
            AddExecutor(ExecutorType.Activate, King, ReviveFromGrave);
            AddExecutor(ExecutorType.Activate, Berfomet, () => Card.Location == CardLocation.Grave
                && Duel.Player == 1 && Ready() && !Duel.CurrentChain.Any());
            AddExecutor(ExecutorType.Activate, Fusion, Fuse);
            AddExecutor(ExecutorType.Activate, Poly, Fuse);

            AddExecutor(ExecutorType.Summon, Wing, TributeForWing);
            AddExecutor(ExecutorType.Summon, Abyss, () => !Field(Abyss) && !Hand(Fusion));
            AddExecutor(ExecutorType.Summon, Imp, () => !Hand(Fusion) && !Hand(Poly));
            AddExecutor(ExecutorType.MonsterSet, Tao);
            AddExecutor(ExecutorType.MonsterSet, Coatl);
            AddExecutor(ExecutorType.SpellSet, Fusion, () => Bot.GetSpellCountWithoutField() < 5);
            FinishRoutes();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null)
                return;
            if (card.Location == CardLocation.MonsterZone)
                _fieldEffects.Add(card.Id);
            if (card.IsCode(Coatl) && card.Location == CardLocation.Hand)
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
                || ActivateDescription == Util.GetStringId(Mirror, 1));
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
                || ActivateDescription == Util.GetStringId(Mirror, 1))
                return false;
            if (Duel.CurrentChain.Count != 0)
                return Respond() && Duel.ChainTargets.Contains(Card);
            if (Duel.Player == 1)
                return Bot.HasInDeck(Wing, Gazelle, Coatl);
            if (!DefaultCheckWhetherBotCanSearch() && !Hand(Fusion) && !Hand(Poly))
                return false;
            // A free-chain prompt can precede the idle menu for Apprentice or Lars.
            if (CurrentTiming != -1 && Field(Berfomet) && !UnderMaxxC()
                && (Field(Apprentice) || Hand(Apprentice)) && Bot.HasInExtra(Lars))
                return false;
            return !UnderMaxxC() || !Field(King) && !Field(Berfomet);
        }

        private bool TributeForWing()
        {
            // After a stopped Apprentice, trade the lone spent body for a new
            // search. There is only one possible tribute and no queued choice.
            if (!CanSearch() || _fieldEffects.Contains(Wing) || Bot.GetMonsterCount() != 1
                || !Live(Gazelle) || !(Live(Fusion) || Hand(Poly)))
                return false;
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(Apprentice, Imp, Tao, Coatl));
        }

        private bool ReviveFromGrave()
        {
            if (Card.Location != CardLocation.Grave || Duel.Player != 1 || !Ready())
                return false;
            if (Duel.CurrentChain.Count > 0)
                return Respond() && Duel.ChainTargets.Contains(Card);
            // Leave King available until Berfomet sends the Statue. Mirror is
            // LIGHT, so use its tag-out before imposing the DARK summon lock.
            if (Grave(Abyss))
                return true;
            if (Field(Wing) && Hand(Gazelle) && Bot.HasInSpellZone(Fusion)
                && !_fieldEffects.Contains(Berfomet) && Bot.HasInDeck(Abyss) && Bot.HasInExtra(Berfomet))
                return false;
            return Grave(Mirror) || Grave(Wing) || Grave(Gazelle) || Grave(Berfomet)
                || Grave(Apprentice) || Enemy.HasAttackingMonster();
        }

        private bool SummonApprentice()
        {
            if (UnderMaxxC() || Card.Location != CardLocation.Hand)
                return false;
            if (Field(King) && (Field(Mirror) || !Hand(Poly)) && !EnemyBoard())
                return false;
            if (!DefaultCheckWhetherBotCanSearch() && !Field(Berfomet) && !Hand(Fusion) && !Hand(Poly))
                return false;
            if (Field(Gazelle) && (Hand(Imp) || Hand(Wing)) && (Hand(Fusion) || Hand(Poly)))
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
            if (card.IsCode(Patchwork, Abyss))
                return 0;
            if (card.IsCode(Imp) && (!Field(Gazelle) || !Hand(Poly) && !Hand(Fusion)))
                return 1;
            if (Bot.Hand.Count(c => c.IsCode(card.Id)) > 1)
                return 2;
            if (card.IsCode(Tao) && Grave(Mirror))
                return 3;
            if (card.IsCode(Fusion, Mirror, Gazelle) || card.IsCode(Poly) && Field(King))
                return 100;
            if (card.IsCode(Wing, Coatl, Poly))
                return 6;
            return 5;
        }

        private bool SummonLars()
        {
            if (UnderMaxxC() || !Field(Apprentice) || !Field(Berfomet))
                return false;
            List<ClientCard> pair = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), 6, 2)
                .FirstOrDefault(p => p.Any(c => c.IsCode(Apprentice)) && p.Any(c => c.IsCode(Berfomet)));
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
            bool locked = Field(Abyss) && Bot.HasInMonstersZone(Abyss, notDisabled: true, faceUp: true);
            HashSet<int> results = new HashSet<int>(extra.Where(c => c != null && c.Controller == 0
                && (!locked || Dark(c))).Select(c => c.Id));
            foreach (FusionLine line in Routes(pool, spell))
            {
                if (!results.Contains(line.Result) || line.Materials.Any(c => c == null))
                    continue;
                if (spell == Fusion && !line.Materials.Any(c => Race(c, CardRace.Beast | CardRace.Fiend)))
                    continue;
                return line;
            }
            return null;
        }

        private IEnumerable<FusionLine> Routes(List<ClientCard> pool, int spell)
        {
            ClientCard gazelle = pool.FirstOrDefault(c => c.IsCode(Gazelle) && Race(c, CardRace.Beast));
            ClientCard wing = pool.FirstOrDefault(c => c.IsCode(Wing) && Race(c, CardRace.Fiend));
            ClientCard imp = pool.FirstOrDefault(c => c.IsCode(Imp) && Race(c, CardRace.Fiend));
            ClientCard mirror = pool.FirstOrDefault(c => c.IsCode(Mirror) && Race(c, CardRace.Illusion));
            ClientCard king = pool.FirstOrDefault(c => c.IsCode(King) && Race(c, CardRace.Beast));
            ClientCard chimera = pool.FirstOrDefault(c => c.CurrentCode == FlyingBeast && !c.IsCode(IllusionBeast));
            ClientCard illusion = pool.FirstOrDefault(c => c != chimera && Race(c, CardRace.Illusion));
            bool canSend = !_fieldEffects.Contains(Berfomet)
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
            bool canRip = !_fieldEffects.Contains(King);
            int enemyCards = Enemy.GetMonsterCount() + Enemy.GetSpellCount();

            if (Duel.Player == 1 && canSend && Grave(King) && !Grave(Abyss) && Bot.HasInDeck(Abyss))
                yield return new FusionLine(Berfomet, wing, gazelle);

            if (Duel.Player == 0 && !Field(King) && !Field(Berfomet) && canRip)
            {
                if (wing != null && wing.Location == CardLocation.MonsterZone)
                    yield return new FusionLine(King, wing, gazelle);
                if (UnderMaxxC() && canSend && !Grave(Mirror))
                    yield return new FusionLine(Berfomet, gazelle, mirror ?? imp ?? wing ?? illusion);
                yield return new FusionLine(King, gazelle, imp);
                if (canSend && !UnderMaxxC() && Bot.HasInDeck(Tao))
                    yield return new FusionLine(Berfomet, gazelle, mirror);
                yield return new FusionLine(King, gazelle, wing);
                yield return new FusionLine(King, gazelle, pool.FirstOrDefault(c => c.IsCode(Abyss)
                    && c.Location == CardLocation.Hand && Race(c, CardRace.Fiend)));
            }

            if (Duel.Player == 0 && !UnderMaxxC())
            {
                // Patchwork line. Spend Poly here and retain the recovered quick-play.
                if (spell == Poly && canSend && !Field(Mirror) && Bot.HasInDeck(Tao))
                    yield return new FusionLine(Berfomet, king, mirror);
                if (canRip && !Field(King))
                    yield return new FusionLine(King, wing, gazelle);
                if (!Field(King) && canSend && !Field(Berfomet))
                {
                    yield return new FusionLine(Berfomet, gazelle, illusion);
                    yield return new FusionLine(Berfomet, wing ?? imp, mirror ?? illusion);
                }
                if (Duel.Phase == DuelPhase.Main1 && Duel.Turn > 1 && !Field(IllusionBeast)
                    && Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack < 3100))
                {
                    ClientCard[] attackers = pool.Where(c => c != chimera && Race(c, CardRace.Illusion))
                        .OrderByDescending(c => c.Location == CardLocation.Hand).Take(3).ToArray();
                    if (attackers.Length > 0)
                        yield return new FusionLine(IllusionBeast, new[] { chimera }.Concat(attackers).ToArray());
                }
            }

            if (enemyCards > 0 && !_fieldEffects.Contains(Guardian) && !UnderMaxxC()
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
            if (Duel.Player == 1 && canRip && !Field(King) && !Field(Berfomet))
                yield return new FusionLine(King, wing ?? imp, gazelle);
            if (enemyCards > 0 && !Field(Dragostapelia) && !UnderMaxxC()
                && (Duel.Player == 1 || Duel.Phase == DuelPhase.Main2))
            {
                ClientCard fusion = pool.FirstOrDefault(c => c.IsCode(King, Berfomet) && c.HasType(CardType.Fusion));
                ClientCard dark = pool.FirstOrDefault(c => c != fusion && Dark(c) && c.IsCode(Wing, Imp, Apprentice));
                yield return new FusionLine(Dragostapelia, fusion, dark);
            }
        }

        private static IEnumerable<FusionLine> GuardianLines(List<ClientCard> pool, int onField, int spell)
        {
            // Restrict the choices to the current field and one copy per hand
            // name. Guardian requires three different *current* names.
            List<ClientCard> field = pool.Where(c => c.Location == CardLocation.MonsterZone
                && !c.IsCode(Abyss, Lars, Guardian, Dragostapelia, IllusionBeast))
                .OrderByDescending(c => c.IsCode(Wing, Gazelle)).ToList();
            List<ClientCard> hand = pool.Where(c => c.Location == CardLocation.Hand)
                .OrderByDescending(c => c.IsCode(Gazelle, Wing, Imp))
                .GroupBy(c => c.CurrentCode).Select(g => g.First()).ToList();
            List<ClientCard> pair = onField == 2 ? field : hand;
            foreach (ClientCard first in onField == 2 ? hand : field)
            {
                for (int i = 0; i < pair.Count; ++i)
                {
                    if (pair[i].CurrentCode == first.CurrentCode)
                        continue;
                    ClientCard third = pair.Skip(i + 1).FirstOrDefault(c => c.CurrentCode != first.CurrentCode
                        && c.CurrentCode != pair[i].CurrentCode && (spell == Poly || Race(first, CardRace.Beast | CardRace.Fiend)
                            || Race(pair[i], CardRace.Beast | CardRace.Fiend) || Race(c, CardRace.Beast | CardRace.Fiend)));
                    if (third != null)
                        yield return new FusionLine(Guardian, first, pair[i], third);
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
                    if (source == Tao || source == Wing)
                        return Prefer(cards, min, max, Mirror, Apprentice, Coatl, IllusionBeast);
                    if (source == King)
                        return Prefer(cards, min, max, Abyss, Mirror, Berfomet, Wing, Apprentice, Gazelle);
                }
                if (source == Berfomet && hint == HintMsg.SpSummon && cards.All(c => c.Location == CardLocation.Removed))
                    return Prefer(cards, min, max, King, Mirror, Coatl, Apprentice, Gazelle);
                if (source == Lars && hint == HintMsg.Disable || source == Dragostapelia && hint == HintMsg.Faceup)
                {
                    ChainInfo previous = Duel.CurrentChainInfo.Reverse().Skip(1).FirstOrDefault();
                    if (previous != null && previous.ActivatePlayer == 1 && cards.Contains(previous.RelatedCard) && min <= 1)
                        return new[] { previous.RelatedCard };
                    return Threat(cards, min, max);
                }
                return null;
            }

            if (source == Fusion || source == Poly)
                return FusionPrompt(link, cards, min, max, hint, cancelable);
            if (source == Guardian && hint == HintMsg.Destroy)
                return Threat(cards, min, max);
            if (!cards.All(c => c.Controller == 0 && c.Location == CardLocation.Deck))
                return null;
            if (source == Mirror && hint == HintMsg.SpSummon)
            {
                if (!Hand(Gazelle) && (Hand(Wing) || Hand(Imp)) && (Hand(Fusion) || Hand(Poly))
                    && (_fieldEffects.Contains(Wing) || !DefaultCheckWhetherBotCanSearch()))
                    return Prefer(cards, min, max, Gazelle, Wing, Coatl);
                return Prefer(cards, min, max, Wing, Gazelle, Coatl);
            }
            if (source == Berfomet && hint == HintMsg.ToGrave)
            {
                if (Duel.Player == 1 && Grave(King) && !Grave(Abyss))
                    return Prefer(cards, min, max, Abyss, Mirror, Coatl);
                if (Grave(Mirror) && !UnderMaxxC() && !Field(Mirror) && Duel.Player == 0)
                    return Prefer(cards, min, max, Tao, Coatl, Abyss);
                return Grave(Mirror) ? Prefer(cards, min, max, Coatl, Abyss, Tao)
                    : Prefer(cards, min, max, Mirror, Coatl, Abyss);
            }
            if (hint != HintMsg.AddToHand)
                return null;
            switch (source)
            {
                case Wing:
                    // SelectSubGroup may offer 1..2 together or repeat with
                    // min=0 after one pick. Always take both different names.
                    List<ClientCard> pair = cards.Where(c => c.IsCode(Gazelle, Fusion))
                        .GroupBy(c => c.Id).Select(g => g.First())
                        .OrderByDescending(c => c.IsCode(Hand(Fusion) ? Gazelle : Fusion)).Take(max).ToList();
                    return pair.Count > 0 && pair.Count >= min ? pair : null;
                case Gazelle:
                    if (link.ActivateLocation != CardLocation.Grave)
                        return Hand(Fusion) && !Hand(Wing) ? Prefer(cards, min, max, Wing, Fusion)
                            : Prefer(cards, min, max, Fusion, Wing);
                    if (Duel.Player == 1)
                        return Prefer(cards, min, max, Mirror, Apprentice, Coatl);
                    if (!UnderMaxxC() && !_fieldEffects.Contains(Apprentice) && !Hand(Apprentice)
                        && (Field(Berfomet) || Field(King) && !Field(Mirror) && (Hand(Poly) || Hand(Patchwork))))
                        return Prefer(cards, min, max, Apprentice, Coatl, Mirror);
                    return IllusionSearch(cards, min, max);
                case Apprentice:
                    return IllusionSearch(cards, min, max);
                case Coatl:
                    if (UnderMaxxC() && (Field(King) || Field(Berfomet)))
                        return Prefer(cards, min, max, Gazelle, Mirror, Wing);
                    if (!Hand(Gazelle) && !Field(Gazelle) && !Field(King) && !Field(Berfomet)
                        && (Hand(Mirror) || Hand(Imp) || Hand(Patchwork)))
                        return Prefer(cards, min, max, Gazelle, Mirror, Wing);
                    if (Field(Gazelle) && !Hand(Fusion) && Hand(Poly) && !Hand(Imp))
                        return Prefer(cards, min, max, Wing, Mirror, Gazelle);
                    return Prefer(cards, min, max, Mirror, Gazelle, Wing);
                case Patchwork:
                    return Prefer(cards, min, max, Poly, Imp);
                case Imp:
                    return Prefer(cards, min, max, Patchwork, Imp);
            }
            return null;
        }

        private IList<ClientCard> IllusionSearch(IList<ClientCard> cards, int min, int max)
        {
            if (!_coatlDiscarded && !Hand(Coatl) && !Grave(Coatl))
                return Prefer(cards, min, max, Coatl, Mirror, Apprentice);
            return Prefer(cards, min, max, Mirror, Apprentice, Coatl);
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
                return Prefer(cards, min, max, King, Berfomet, Guardian, Dragostapelia, IllusionBeast);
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
            if (link != null && link.IsActivateCode(Fusion) && link.ActivateLocation == CardLocation.Grave)
            {
                int recover = options.IndexOf(Util.GetStringId(Fusion, 2));
                if (recover >= 0)
                    return recover;
            }
            return base.OnSelectOption(options);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == Wing || cardId == Abyss || Duel.Player == 1 && cardId == Mirror)
                && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            return attackers.FirstOrDefault(c => c.IsCode(IllusionBeast) && !c.IsDisabled())
                ?? base.OnSelectAttacker(attackers, defenders);
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (attacker.IsCode(IllusionBeast) && !attacker.IsDisabled())
            {
                // The first hit leaves the target at 0 ATK for the repeat attacks.
                return base.OnSelectAttackTarget(attacker, defenders.OrderByDescending(c => c.IsAttack())
                    .ThenBy(c => c.IsFaceup() ? c.Attack : int.MaxValue).ToList());
            }
            return base.OnSelectAttackTarget(attacker, defenders);
        }
    }
}
