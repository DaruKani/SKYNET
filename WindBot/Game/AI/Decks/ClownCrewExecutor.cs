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
        private const int Cuisine = 14283055;
        private const int Poissonniere = 46485778;
        private const int Couverture = 26435595;
        private int _deckEffectsLockedThrough = -1;

        public ClownCrewExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Bianco, () => Ready()
                && (ActivateDescription != Util.GetStringId(Bianco, 2) || Hand(Bianco) || Hand(Cappello)));
            AddExecutor(ExecutorType.Activate, Meteor, Ready);
            AddExecutor(ExecutorType.Activate, Diabolo, Ready);
            AddExecutor(ExecutorType.Activate, Fiends, Ready);
            AddExecutor(ExecutorType.Activate, Dristy, () => Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Link)));
            AddExecutor(ExecutorType.Activate, Poissonniere, PoissonniereEffect);
            AddExecutor(ExecutorType.Activate, Cuisine, CuisineEffect);
            AddExecutor(ExecutorType.Activate, Cappello, () => Card.Location != CardLocation.Hand
                || (!Bot.HasInSpellZone(Cappello) && !PreparingRitual()));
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
            AddExecutor(ExecutorType.Summon, Poissonniere, () => Searchable(Flair)
                && !Hand(Flair) && !Hand(Cappello) && !Field(Bianco));
            AddExecutor(ExecutorType.SpSummon, Kuriboh, LinkKuriboh);
            AddExecutor(ExecutorType.Activate, Kuriboh, () => Card.Location == CardLocation.MonsterZone
                && Enemy.BattlingMonster != null);
            FinishRoutes();
        }

        public override void OnChainSolved(int chainIndex)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && !Duel.IsCurrentSolvingChainNegated()
                && link.HasLocation(CardLocation.SpellZone)
                && (link.IsActivateCode(Malabarisme, Soiree)
                    || link.IsActivateCode(Matinee) && link.ActivateDescription == Util.GetStringId(Matinee, 0)))
                _deckEffectsLockedThrough = Duel.Turn + 1;
            base.OnChainSolved(chainIndex);
        }

        // A newly drawn Cappello should not take the release intended for Diabolo.
        private bool PreparingRitual()
        {
            return Field(Poissonniere) && Field(Bianco) && Hand(Flair) && Grave(Rehearsal)
                && Duel.MainPhase != null && Duel.MainPhase.ActivableCards.Any(c => c != null
                    && (c.IsCode(Matinee) || c.IsCode(Rehearsal) && c.Location == CardLocation.Grave && Field(Diabolo)));
        }

        private bool CuisineEffect()
        {
            if (Duel.Player != 0 || !Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Duel.Turn > 1 && Bot.GetFaceupMonsters().Any(c => c.IsAttack());
            return (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && Duel.GetCurrentChainCard() == null && Live(Poissonniere) && Bot.HasInExtra(Couverture)
                && Searchable(Flair) && !Hand(Flair) && !Hand(Cappello)
                && !Field(Bianco) && (Hand(Poissonniere) || Duel.Turn > _deckEffectsLockedThrough);
        }

        private bool PoissonniereEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Extra)
                return true;
            if (Card.Location == CardLocation.SpellZone)
                return Bot.HasInMonstersZone(Flair, faceUp: true);
            return Card.Location == CardLocation.MonsterZone && Searchable(Flair);
        }

        private bool LinkKuriboh()
        {
            if (!Bot.HasInMonstersZone(Flair, faceUp: true) || Field(Kuriboh)) return false;
            ClientCard cook = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(Poissonniere));
            // Cuisine restricts Link materials for this turn. Leave the Ritual on the field.
            if (cook == null) return !Hand(Bianco);
            AI.SelectMaterials(new[] { cook });
            return true;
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
                Util.GetStringId(Poissonniere, 3), Util.GetStringId(Cappello, 3), Util.GetStringId(Fiends, 2),
                Util.GetStringId(Meteor, 2), Util.GetStringId(Diabolo, 2),
                Util.GetStringId(Flair, 3), Util.GetStringId(Soiree, Hand(Bianco) ? 2 : 3),
                Util.GetStringId(Bianco, Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() && !c.IsCode(Couverture)) ? 4 : 3)
            };
            foreach (int desc in preferred)
                if (options.Contains(desc)) return options.IndexOf(desc);
            return base.OnSelectOption(options);
        }

        public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
            int sum, int min, int max, int hint, bool exactEqual)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(Rehearsal) && sum == 1 && !exactEqual
                && mandatoryCards.Count == 0)
                return Prefer(cards, 1, 1, Diabolo, Fiends, Meteor, Cappello);
            return base.OnSelectSum(cards, mandatoryCards, sum, min, max, hint, exactEqual);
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
            if (source == Cuisine)
            {
                if (RouteLink().HasLocation(CardLocation.Grave))
                    return cards.Where(c => c.Controller == 0 && c.IsFaceup() && c.IsAttack())
                        .OrderByDescending(c => c.Attack).Take(min).ToList();
                // The first selection goes to our field, the second to the opponent.
                return hint == Util.GetStringId(Cuisine, 3) ? Prefer(cards, min, max, Couverture)
                    : Prefer(cards, min, max, Poissonniere, Couverture);
            }
            if (source == Poissonniere)
                return Prefer(cards, min, max, Flair);
            if (source == Cappello)
                return hint == HintMsg.ToGrave ? Prefer(cards, min, max, Finale, NewFace)
                    : Prefer(cards, min, max, Fiends, Meteor, Diabolo);
            if (source == Finale && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(Rehearsal) ? Bianco : Flair, Cappello, Bianco);
            if (source == Flair && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(Rehearsal) ? Cappello : Rehearsal, Malabarisme, Matinee);
            if (source == Flair && hint == HintMsg.Discard)
            {
                if (Bot.HasInMonstersZone(Poissonniere) && Hand(Rehearsal) && Bot.HasInExtra(Meteor)
                    && cards.Any(c => c.Controller == 0 && c.IsCode(Flair)))
                    return Prefer(cards, min, max, Flair);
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
            if (source == Rehearsal && RouteLink().HasLocation(CardLocation.Grave))
                return Prefer(cards, min, max, Diabolo, Flair, Fiends, Meteor);
            if (source == Rehearsal && Bot.HasInMonstersZone(Poissonniere)
                && cards.Any(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.IsCode(Poissonniere)))
                return Prefer(cards, min, max, Poissonniere);
            if (source == Rehearsal || (source == Finale && hint != HintMsg.Destroy && hint != HintMsg.Discard))
                return Prefer(cards, min, max, Fiends, Cappello, Diabolo, Meteor, Flair);
            if (source == Fiends)
                return Prefer(cards, min, max, Field(Matinee) || Hand(Matinee) ? Malabarisme : Matinee, Rehearsal);
            if (source == Diabolo)
                return Prefer(cards, min, max, Soiree, Finale, NewFace);
            if (source == Matinee)
            {
                if (hint == HintMsg.Set) return Prefer(cards, min, max, Soiree, Finale, Malabarisme);
                if (Field(Bianco) && Grave(Diabolo) && Bot.HasInSpellZone(Soiree) && !Hand(Flair))
                    return Prefer(cards, min, max, Meteor, Fiends, Diabolo);
                return Prefer(cards, min, max, Field(Bianco) ? Diabolo : Flair, Fiends, Meteor);
            }
            if ((source == Malabarisme || source == Soiree) && hint == HintMsg.SpSummon)
            {
                int count = Math.Min(2, Math.Min(cards.Count, max));
                // SelectSubGroup offers one item at a time. Once the first
                // choice can stand, diversify the tribute types for Matinee.
                int second = Field(Matinee) || Bot.HasInSpellZone(Matinee) ? Diabolo : Fiends;
                if (min == 0)
                    return Prefer(cards, min, max, second, Diabolo, Fiends, Flair);
                // Without a Flair to recover, Diabolo and Fiends set both back-row pieces.
                if (source == Malabarisme && Hand(Bianco) && Grave(Rehearsal) && !Grave(Flair)
                    && !Hand(Flair) && !Bot.HasInSpellZone(Matinee) && !Hand(Matinee))
                    return Prefer(cards, Math.Max(min, count), max, Diabolo, Fiends, Meteor, Flair);
                return Prefer(cards, Math.Max(min, count), max, Meteor, second, Diabolo, Flair);
            }
            if (source == Meteor)
            {
                if (Bot.HasInSpellZone(Poissonniere) && Grave(Rehearsal) && !Hand(Flair))
                    return Prefer(cards, min, max, Flair, Malabarisme, Rehearsal, Cappello);
                return Prefer(cards, min, max, Malabarisme, Rehearsal, Cappello, Flair);
            }
            if (source == Soiree || (source == Bianco && hint == HintMsg.Summon))
                return Prefer(cards, min, max, Bianco, Cappello);
            if (source == Bianco || source == Flair || source == Malabarisme
                || source == NewFace || source == Finale)
                return Threat(cards, min, max);
            return null;
        }
    }
}
