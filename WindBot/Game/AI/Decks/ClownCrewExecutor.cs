using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("ClownCrew", "AI_ClownCrew")]
    public class ClownCrewExecutor : RouteExecutor
    {
        private const int Cappello = 19491080;
        private const int Flair = 42759961;
        private const int Bianco = 82159583;
        private const int Rehearsal = 20448151;
        private const int Malabarisme = 83232904;
        private const int Matinee = 57847269;
        private const int Soiree = 70058649;
        private const int Finale = 84031736;
        private const int NewFace = 6547248;
        private const int Fiends = 91237821;
        private const int Meteor = 93172951;
        private const int Diabolo = 31533473;
        private const int Dristy = 30109445;
        private const int Kuriboh = 41999284;

        public ClownCrewExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Bianco, () => Ready()
                && (ActivateDescription != Util.GetStringId(Bianco, 2) || Hand(Bianco) || Hand(Cappello)));
            AddExecutor(ExecutorType.Activate, Meteor);
            AddExecutor(ExecutorType.Activate, Diabolo);
            AddExecutor(ExecutorType.Activate, Fiends);
            AddExecutor(ExecutorType.Activate, Dristy, () => Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Link)));
            AddExecutor(ExecutorType.Activate, Cappello, () => Card.Location != CardLocation.Hand || !Bot.HasInSpellZone(Cappello));
            AddExecutor(ExecutorType.Activate, Finale, FinaleEffect);
            AddExecutor(ExecutorType.Activate, Flair, () => Card.Location == CardLocation.Hand
                ? DefaultCheckWhetherBotCanSearch() : Enemy.GetFaceupMonsters().Any(c => !c.HasType(CardType.Link)));
            AddExecutor(ExecutorType.Activate, Rehearsal, RehearsalEffect);
            AddExecutor(ExecutorType.Activate, Matinee, () => ActivateDescription != Util.GetStringId(Matinee, 1)
                || DefaultCheckWhetherBotCanDraw());
            AddExecutor(ExecutorType.Activate, Malabarisme, () => Card.Location == CardLocation.Grave
                ? EnemyBoard() && Bot.GetMonsterCount() > 1 : Duel.Player == 0 ? Duel.GetCurrentChainCard() == null : Respond());
            AddExecutor(ExecutorType.Activate, Soiree, () => Card.Location == CardLocation.Grave
                ? Hand(Bianco) : Duel.Player == 1 || !Field(Bianco));
            AddExecutor(ExecutorType.Activate, NewFace, () => ActivateDescription != Util.GetStringId(NewFace, 1)
                || Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Summon, Bianco);
            AddExecutor(ExecutorType.Summon, Cappello, () => Bot.GetMonsterCount() > 0 && !Hand(Bianco));
            AddExecutor(ExecutorType.SpSummon, Kuriboh, () => Field(Flair) && !Hand(Bianco) && !Field(Kuriboh));
            AddExecutor(ExecutorType.Activate, Kuriboh, () => Card.Location == CardLocation.MonsterZone
                && Enemy.BattlingMonster != null);
            FinishRoutes();
        }

        private bool FinaleEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return DefaultCheckWhetherBotCanSearch() && (Field(Cappello) || Field(Meteor)
                    || Field(Fiends) || Field(Diabolo) || Hand(Flair));
            return Enemy.GetFaceupMonsters().Any() || Enemy.GetSpells().Any(c => c.IsFaceup());
        }

        private bool RehearsalEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return Hand(Flair) && Field(Bianco) && (Field(Diabolo) || Field(Fiends));
            return Searchable(Bianco) && (Bot.Hand.Any(c => c.IsMonster()) || Bot.GetMonsterCount() > 0);
        }

        public override int OnSelectOption(IList<int> options)
        {
            // The tribute triggers have two branches. Match descriptions, since the
            // core removes an unavailable branch instead of reserving its index.
            int[] preferred =
            {
                Util.GetStringId(Cappello, 3), Util.GetStringId(Fiends, 2),
                Util.GetStringId(Meteor, 2), Util.GetStringId(Diabolo, 2),
                Util.GetStringId(Flair, 3), Util.GetStringId(Soiree, Hand(Bianco) ? 2 : 3),
                Util.GetStringId(Bianco, Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled()) ? 4 : 3)
            };
            foreach (int desc in preferred)
                if (options.Contains(desc)) return options.IndexOf(desc);
            return base.OnSelectOption(options);
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            int[] triggers = { Meteor, Field(Matinee) ? Diabolo : Fiends, Diabolo, Fiends, Cappello, Flair };
            List<ClientCard> ordered = cards.Where(c => c.Controller == 0)
                .OrderBy(c => triggers.Contains(c.Id) ? Array.IndexOf(triggers, c.Id) : triggers.Length)
                .ThenBy(c => c.Attack).ToList();
            return AI.FindTributeSelection(ordered, min, max);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == Cappello)
                return hint == HintMsg.ToGrave ? Prefer(cards, min, max, Finale, NewFace)
                    : Prefer(cards, min, max, Fiends, Meteor, Diabolo);
            if (source == Finale && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(Rehearsal) ? Bianco : Flair, Cappello, Bianco);
            if (source == Flair && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(Rehearsal) ? Cappello : Rehearsal, Malabarisme, Matinee);
            if (source == Flair && hint == HintMsg.Discard)
            {
                // With Fiends in play it can pay Rehearsal. Otherwise retain Flair
                // as the release in hand and pitch a duplicate or graveyard utility.
                List<ClientCard> costs = cards.Where(c => c.Controller == 0)
                    .OrderBy(c => c.IsCode(Rehearsal)).ThenBy(c => !Field(Fiends) && c.IsCode(Flair))
                    .ThenByDescending(c => c.IsCode(NewFace, Finale, Soiree))
                    .ThenByDescending(c => Bot.Hand.Count(h => h.Id == c.Id)).Take(min).ToList();
                return costs.Count == min ? costs : null;
            }
            if (source == Rehearsal && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Bianco, Hand(Malabarisme) ? Matinee : Malabarisme, Soiree);
            if (source == Rehearsal || (source == Finale && hint != HintMsg.Destroy && hint != HintMsg.Discard))
                return Prefer(cards, min, max, Fiends, Cappello, Diabolo, Meteor, Flair);
            if (source == Fiends)
                return Prefer(cards, min, max, Field(Matinee) || Hand(Matinee) ? Malabarisme : Matinee, Rehearsal);
            if (source == Diabolo)
                return Prefer(cards, min, max, Soiree, Finale, NewFace);
            if (source == Matinee)
                return hint == HintMsg.Set ? Prefer(cards, min, max, Soiree, Finale, Malabarisme)
                    : Prefer(cards, min, max, Field(Bianco) ? Diabolo : Flair, Fiends, Meteor);
            if ((source == Malabarisme || source == Soiree) && hint == HintMsg.SpSummon)
            {
                int count = Math.Min(2, Math.Min(cards.Count, max));
                // SelectSubGroup offers one item at a time. Once the first
                // choice can stand, diversify the tribute types for Matinee.
                int second = Field(Matinee) || Bot.HasInSpellZone(Matinee) ? Diabolo : Fiends;
                if (min == 0)
                    return Prefer(cards, min, max, second, Diabolo, Fiends, Flair);
                return Prefer(cards, Math.Max(min, count), max, Meteor, second, Diabolo, Flair);
            }
            if (source == Meteor)
                return Prefer(cards, min, max, Malabarisme, Rehearsal, Cappello, Flair);
            if (source == Soiree || (source == Bianco && hint == HintMsg.Summon))
                return Prefer(cards, min, max, Bianco, Cappello);
            if (source == Bianco || source == Flair || source == Malabarisme
                || source == NewFace || source == Finale)
                return Threat(cards, min, max);
            return null;
        }
    }
}
