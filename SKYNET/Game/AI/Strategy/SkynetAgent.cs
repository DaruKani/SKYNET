using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

namespace Skynet.Game.AI.Strategy
{
    public sealed class SkynetAgent : DefaultExecutor, IRankedDecisionPolicy
    {
        private readonly SkynetPolicy _policy;
        private readonly SwordsoulStrategy _swordsoul;
        private readonly ChimeraStrategy _chimera;
        private readonly SkyStrikerStrategy _sky;
        internal SkyStrikerLab Lab { get; set; }
        public SkynetLearningSession Learning { get; set; }
        public DecisionTrace Trace { get; set; }

        public SkynetAgent(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            // DefaultExecutor owns useful observed-state and battle handling.
            // Its constructor's ordered card rules do not participate here.
            Executors.Clear();
            _swordsoul = new SwordsoulStrategy(duel);
            _chimera = new ChimeraStrategy(duel);
            _sky = new SkyStrikerStrategy(duel);
            _policy = new SkynetPolicy(duel, _swordsoul, _chimera, _sky);
        }

        public LegalAction ChooseAction(IList<LegalAction> actions)
        {
            if (actions == null)
                throw new ArgumentNullException("actions");
            var timer = _sky.Active && Trace != null && Trace.CanWrite
                ? System.Diagnostics.Stopwatch.StartNew() : null;
            var admitted = new List<LegalAction>();
            var features = new List<IDictionary<string, double>>();
            var scores = new List<double>();
            List<DecisionTraceOffer> traceOffers = Trace != null && Trace.CanWrite
                ? new List<DecisionTraceOffer>() : null;
            bool hasMandatory = actions.Any(action => action != null && action.IsMandatory);
            foreach (LegalAction action in actions)
            {
                if (hasMandatory && (action == null || !action.IsMandatory))
                {
                    if (traceOffers != null)
                        traceOffers.Add(new DecisionTraceOffer(action, null, 0, "A mandatory offer must be selected."));
                    continue;
                }
                string reason;
                ActionEvaluation evaluation = _policy.Evaluate(action, out reason);
                if (traceOffers != null)
                {
                    double effectiveScore = evaluation == null ? 0 : Learning == null
                        ? evaluation.Score : Learning.GetEffectiveScore(evaluation.Features, evaluation.Score);
                    traceOffers.Add(new DecisionTraceOffer(action, evaluation, effectiveScore, reason));
                }
                if (evaluation == null)
                    continue;
                admitted.Add(action);
                features.Add(evaluation.Features);
                scores.Add(evaluation.Score);
            }

            if (admitted.Count == 0)
            {
                if (traceOffers != null)
                    Trace.Write(traceOffers, null, false, Learning == null ? "heuristic-v1" : Learning.ModelVersion);
                return null;
            }
            int chosen = 0;
            if (Learning != null)
                chosen = Learning.Choose(features, scores);
            else
            {
                for (int i = 1; i < scores.Count; ++i)
                    if (scores[i] > scores[chosen])
                        chosen = i;
            }
            if (chosen < 0 || chosen >= admitted.Count)
                throw new InvalidOperationException("SKYNET returned an index outside its admitted offers.");
            int original = chosen;
            if (Lab != null && !hasMandatory && _sky.Active)
                chosen = Lab.Select(admitted, scores, chosen);
            if (timer != null)
                Logger.DebugWriteLine("[SkyStriker] rankUs=" +
                    timer.ElapsedTicks * 1000000L / System.Diagnostics.Stopwatch.Frequency + " offers=" + actions.Count);
            if (traceOffers != null)
                Trace.Write(traceOffers, admitted[chosen], Learning != null && Learning.SamplesDecisions,
                    Lab != null ? Lab.Version : Learning == null ? "heuristic-v1" : Learning.ModelVersion,
                    chosen != original);
            return admitted[chosen];
        }

        public void OnActionCommitted(LegalAction action)
        {
            _swordsoul.OnActionCommitted(action);
            _chimera.OnActionCommitted(action);
            _sky.OnActionCommitted(action);
        }

        public void OnDuelStarted()
        {
            _sky.Start();
            if (Lab != null) Lab.Begin(_sky.Active);
            _swordsoul.ResetTurnState();
            _chimera.ResetTurnState();
            if (Trace != null)
                Trace.Reset();
            if (Learning != null)
                Learning.BeginDuel();
        }

        public void OnDuelFinished(int result)
        {
            if (Lab != null) Lab.Finish(result);
            _swordsoul.ResetTurnState();
            _chimera.ResetTurnState();
            if (Learning != null)
                Learning.CompleteDuel(result);
        }

        public override bool OnSelectHand()
        {
            return false;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (cards == null || max < min || min < 0 || cards.Count < min)
                return null;

            IList<ClientCard> strategySelection = _sky.SelectCard(cards, min, max, hint, cancelable);
            if (strategySelection != null)
                return Lab == null ? strategySelection : Lab.RouteTarget(cards, strategySelection, hint);
            strategySelection = _swordsoul.SelectCard(cards, min, max, hint, cancelable);
            if (strategySelection != null)
                return strategySelection;
            strategySelection = _chimera.SelectCard(cards, min, max, hint, cancelable);
            if (strategySelection != null)
                return strategySelection;

            ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
            ClientCard activating = Duel.GetCurrentChainCard();
            CardSemantics semantics = null;
            bool ownSource = false;
            if (solving != null)
            {
                ownSource = solving.ActivatePlayer == 0;
                semantics = CardSemantics.Find(solving.ActivateId);
                if (semantics == null && NamedCard.IsAltartAlias(solving.ActivateId, solving.ActivateAlias))
                    semantics = CardSemantics.Find(solving.ActivateAlias);
            }
            else if (activating != null)
            {
                ownSource = activating.Controller == 0;
                semantics = CardSemantics.Find(activating);
            }

            IEnumerable<ClientCard> ordered = null;
            int count = min;
            if (ownSource && semantics != null && semantics.SelectionHint == hint
                && semantics.SelectDuringResolution == (solving != null))
            {
                count = Math.Min(max, Math.Max(1, min));
                if (semantics.Role == EffectRole.Search)
                {
                    ordered = cards.OrderByDescending(c => SkynetPolicy.CardValue(c) + _policy.Synergy(c) * 0.3);
                }
                else if (semantics.Role == EffectRole.Revive)
                {
                    ordered = cards.OrderBy(c => _chimera.PreserveGraveyardProtection(c) ? 1 : 0)
                        .ThenByDescending(c => SkynetPolicy.CardValue(c) + _policy.Synergy(c) * 0.3);
                }
                else if (semantics.Role == EffectRole.DestroyEnemySpell)
                {
                    ordered = cards.OrderByDescending(c => _policy.IsUsefulSpellTarget(c) ? 2 : c.Controller == 1 ? 1 : 0)
                        .ThenByDescending(SkynetPolicy.CardValue);
                }
                else if (semantics.Role == EffectRole.DestroyFaceupMonster
                    || semantics.Role == EffectRole.DestroyStrongestAttacker)
                {
                    // The core supplies the actual tied group at resolution.
                    // If the board changed, an unavoidable own-card choice must
                    // still come from that group, with the cheapest loss first.
                    ordered = cards.OrderByDescending(c => c.Controller == 1 ? SkynetPolicy.CardValue(c) : -SkynetPolicy.CardValue(c));
                }
            }

            // These prompts state what resource is being spent, even when a
            // mandatory effect did not pass through an activation decision.
            if (ordered == null && (hint == HintMsg.Discard || hint == HintMsg.Release
                || hint == HintMsg.FusionMaterial || hint == HintMsg.SynchroMaterial
                || hint == HintMsg.XyzMaterial || hint == HintMsg.LinkMaterial
                || hint == HintMsg.RemoveXyz))
                ordered = cards.OrderBy(SkynetPolicy.CardValue);

            if (ordered == null && ownSource && (hint == HintMsg.AddToHand || hint == HintMsg.SpSummon))
            {
                ordered = cards.OrderByDescending(c => SkynetPolicy.CardValue(c) + _policy.Synergy(c) * 0.3);
                count = Math.Min(max, Math.Max(1, min));
            }

            if (ordered == null)
                return base.OnSelectCard(cards, min, max, hint, cancelable);
            return ordered.Take(Math.Min(count, cards.Count)).ToList();
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            return AI.FindTributeSelection(cards.OrderBy(SkynetPolicy.CardValue).ToList(), min, max);
        }

        public override IList<ClientCard> OnSelectSynchroMaterial(IList<ClientCard> cards,
            IList<ClientCard> mandatoryCards, int sum, int min, int max)
        {
            return _swordsoul.SelectSynchroMaterial(cards, mandatoryCards, sum, min, max)
                ?? base.OnSelectSynchroMaterial(cards, mandatoryCards, sum, min, max);
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (_sky.PreferDirect(attacker, defenders))
                return AI.Attack(attacker, null);
            return base.OnSelectAttackTarget(attacker, defenders);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int selected = _sky.SelectOption(options);
            if (selected < 0)
                selected = _swordsoul.SelectOption(options);
            if (selected < 0)
                selected = _chimera.SelectOption(options);
            return selected >= 0 ? selected : base.OnSelectOption(options);
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            if (_sky.Active && previousLocation == (int)CardLocation.MonsterZone &&
                currentLocation != (int)CardLocation.MonsterZone)
                _sky.OnLeaveMonsterZone(card);
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
        }

        public override void OnSpSummoned()
        {
            _sky.ObserveSummons();
            base.OnSpSummoned();
        }

        public override void OnChainSolved(int chainIndex)
        {
            _sky.ObserveResolution(chainIndex);
            base.OnChainSolved(chainIndex);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            if (Lab != null && player == 1) Lab.ObserveResponse();
            base.OnChaining(player, card);
        }

        public override void OnNewTurn()
        {
            if (Lab != null) Lab.TurnBoundary();
            _sky.NewTurn();
            _swordsoul.ResetTurnState();
            _chimera.ResetTurnState();
            base.OnNewTurn();
        }

        public override void OnNewPhase()
        {
            _swordsoul.ResetPendingProcedure();
            _chimera.ResetPendingProcedure();
            _sky.ClearProcedure();
            base.OnNewPhase();
        }

        public override void OnChainEnd()
        {
            _swordsoul.ResetPendingProcedure();
            _chimera.ResetPendingProcedure();
            _sky.ClearProcedure();
            base.OnChainEnd();
        }

        public override void OnSpSummoning()
        {
            // The core emits summon start after the material-selection procedure.
            _swordsoul.ResetPendingProcedure();
            _chimera.ResetPendingProcedure();
            _sky.ClearProcedure();
            base.OnSpSummoning();
        }

        public override IList<ClientCard> OnSelectPendulumSummon(IList<ClientCard> cards, int min, int max)
        {
            return cards.OrderByDescending(SkynetPolicy.CardValue).Take(Math.Min(max, cards.Count)).ToList();
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            NamedCard data = NamedCard.Get(cardId);
            if (data == null || positions.Count == 0)
                return base.OnSelectPosition(cardId, positions);
            int strongestEnemy = Enemy.GetMonsters().Where(c => c.IsFaceup())
                .Select(c => c.GetDefensePower()).DefaultIfEmpty(0).Max();
            bool defend = data.Attack == 0 || (data.Defense > data.Attack && strongestEnemy >= data.Attack);
            CardPosition preferred = defend ? CardPosition.FaceUpDefence : CardPosition.FaceUpAttack;
            if (positions.Contains(preferred))
                return preferred;
            return positions[0];
        }

        public override bool OnSelectYesNo(int desc)
        {
            bool? selected = _sky.SelectYesNo(desc) ?? _swordsoul.SelectYesNo(desc);
            if (selected.HasValue)
                return selected.Value;
            // Unknown optional sub-effects are not safe exploration candidates.
            // Card-activation prompts use the ranked legal-offer path instead.
            return false;
        }
    }
}
