using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI
{
    /// <summary>
    /// Stateless helpers for short, reactive deck routes. Each deck chooses the next
    /// action from the current board. Effects, prompts and priorities stay in that deck.
    /// </summary>
    public abstract class RouteExecutor : DefaultExecutor
    {
        protected RouteExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, _CardId.MaxxC, DefaultMaxxC);
            AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, DefaultAshBlossomAndJoyousSpring);
            AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, DefaultInfiniteImpermanence);
            AddExecutor(ExecutorType.Activate, _CardId.EffectVeiler, DefaultEffectVeiler);
            AddExecutor(ExecutorType.Activate, _CardId.GhostBelle, DefaultGhostBelleAndHauntedMansion);
            AddExecutor(ExecutorType.Activate, _CardId.CalledByTheGrave, DefaultCalledByTheGrave);
            AddExecutor(ExecutorType.Activate, _CardId.SolemnJudgment, DefaultConservativeSolemnJudgment);
            AddExecutor(ExecutorType.Activate, _CardId.SolemnStrike, DefaultSolemnStrike);
            AddExecutor(ExecutorType.Activate, _CardId.SolemnWarning, DefaultSolemnWarning);
            AddExecutor(ExecutorType.Activate, _CardId.HarpiesFeatherDuster, DefaultHarpiesFeatherDusterFirst);
            AddExecutor(ExecutorType.Activate, _CardId.Raigeki, DefaultRaigeki);
            AddExecutor(ExecutorType.Activate, 73628505, DefaultCheckWhetherBotCanSearch); // Terraforming
        }

        protected void FinishRoutes()
        {
            AddExecutor(ExecutorType.Activate, _CardId.MonsterReborn, DefaultMonsterReborn);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
            AddExecutor(ExecutorType.SpellSet, DefaultSpellSet);
        }

        protected bool Hand(int id) { return Bot.HasInHand(id); }
        protected bool Field(int id) { return Bot.HasInMonstersZone(id, faceUp: true) || Bot.HasInSpellZone(id, faceUp: true); }
        protected bool Grave(int id) { return Bot.HasInGraveyard(id); }
        protected bool Live(int id) { return Hand(id) || Bot.HasInDeck(id); }
        protected bool Searchable(int id) { return DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(id); }
        protected bool Respond() { return Duel.LastChainPlayer == 1 && Duel.GetCurrentChainCard() != null; }
        protected bool EnemyBoard() { return Enemy.GetMonsterCount() + Enemy.GetSpellCount() != 0; }
        protected bool Ready() { return Card != null && !DefaultCheckWhetherCardIsNegated(Card); }

        // Snapshot at activation, even if a cost has already moved or renamed the card.
        protected ChainInfo RouteLink()
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null && Duel.GetCurrentChainCard() != null)
                link = Duel.CurrentChainInfo.LastOrDefault();
            return link != null && link.ActivatePlayer == 0 ? link : null;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            ChainInfo link = RouteLink();
            if (link != null && !AI.HaveSelectedCards())
            {
                IList<ClientCard> result = SelectRoute(link.ActivateId, cards, min, max, hint, cancelable);
                if (result != null)
                    return result;
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        protected virtual IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            return null;
        }

        // Select only the required count, even when optional extra picks would be legal.
        // Fall back to the normal handler if none of the requested identities is offered.
        protected static IList<ClientCard> Prefer(IList<ClientCard> cards, int min, int max, params int[] ids)
        {
            List<ClientCard> own = cards.Where(c => c != null && c.Controller == 0).Distinct().ToList();
            int amount = Math.Max(1, min);
            if (amount > max || own.Count < amount || !own.Any(c => ids.Contains(c.Id)))
                return null;
            return own.OrderBy(c => Priority(c.Id, ids)).ThenBy(c => c.Attack).Take(amount).ToList();
        }

        protected static IList<ClientCard> Threat(IList<ClientCard> cards, int min, int max)
        {
            int amount = Math.Max(1, min);
            if (amount > max)
                return null;
            List<ClientCard> targets = cards.Where(c => c != null && c.Controller == 1).Distinct()
                .OrderByDescending(c => c.IsFaceup() && c.Location == CardLocation.MonsterZone)
                .ThenByDescending(c => c.IsFaceup())
                .ThenByDescending(c => c.IsFaceup() && c.Location == CardLocation.MonsterZone ? c.Attack : 0)
                .Take(amount).ToList();
            return targets.Count == amount ? targets : null;
        }

        private static int Priority(int id, int[] ids)
        {
            int rank = Array.IndexOf(ids, id);
            return rank < 0 ? ids.Length : rank;
        }

        // Score actual legal material pairs without spending the strongest body by default.
        protected bool Synchro(int level, params int[] preferredIds)
        {
            return ChoosePair(Util.GetSynchroMaterials(Bot.GetFaceupMonsters(), level, 1, 1, false, false), preferredIds);
        }

        protected bool Pair(int level, params int[] preferredIds)
        {
            return ChoosePair(Util.GetXyzMaterials(Bot.GetFaceupMonsters(), level, 2), preferredIds);
        }

        private bool ChoosePair(List<List<ClientCard>> pairs, int[] preferredIds)
        {
            List<ClientCard> materials = pairs.OrderBy(pair => pair.Sum(c => Priority(c.Id, preferredIds)))
                .ThenBy(pair => pair.Sum(c => c.Attack)).FirstOrDefault();
            if (materials == null)
                return false;
            AI.SelectMaterials(materials);
            return true;
        }
    }
}
