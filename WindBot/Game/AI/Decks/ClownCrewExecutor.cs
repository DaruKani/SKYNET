using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("ClownCrew", "AI_ClownCrew")]
    public class ClownCrewExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Cappello = 19491080; // Clown Crew Cappello
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int Flair = 42759961; // Clown Crew Flair
            public const int Bianco = 82159583; // Clown Crew Biancaviso
            public const int Poissonniere = 46485778; // Poissonniere de Nouvelles
            public const int MaxxC = 23434538; // Maxx "C"
            public const int GhostBelleHauntedMansion = 73642296; // Ghost Belle & Haunted Mansion

            // Spell Cards
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Rehearsal = 20448151; // Clown Crew Rehearsal
            public const int Malabarisme = 83232904; // Clown Crew Malabarisme
            public const int Matinee = 57847269; // Clown Crew Matinee Operatics
            public const int Cuisine = 14283055; // Concours de Cuisine (Culinary Confrontation)
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Raigeki = 12580477; // Raigeki

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence
            public const int Soiree = 70058649; // Clown Crew Soiree Operations
            public const int Finale = 84031736; // Clown Crew Finale
            public const int NewFace = 6547248; // Clown Crew New Face
            public const int SolemnJudgment = 41420027; // Solemn Judgment

            // Extra Deck
            public const int Fiends = 91237821; // Clown Crew Fiends
            public const int Meteor = 93172951; // Clown Crew Meteor
            public const int Diabolo = 31533473; // Clown Crew Diabolo
            public const int Dristy = 30109445; // Clown Crew Dristy
            public const int Kuriboh = 41999284; // Linkuriboh
            public const int Couverture = 26435595; // Patissciel Couverture
        }

        private int _deckEffectsLockedThrough = -1;

        public ClownCrewExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Bianco, () => Ready()
                && (ActivateDescription != Util.GetStringId(CardId.Bianco, 2) || Hand(CardId.Bianco) || Hand(CardId.Cappello)));
            AddExecutor(ExecutorType.Activate, CardId.Meteor, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Diabolo, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Fiends, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Dristy, () => Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Link)));
            AddExecutor(ExecutorType.Activate, CardId.Poissonniere, PoissonniereEffect);
            AddExecutor(ExecutorType.Activate, CardId.Cuisine, CuisineEffect);
            AddExecutor(ExecutorType.Activate, CardId.Cappello, () => Card.Location != CardLocation.Hand
                || (!Bot.HasInSpellZone(CardId.Cappello) && !PreparingRitual()));
            AddExecutor(ExecutorType.Activate, CardId.Finale, FinaleEffect);
            AddExecutor(ExecutorType.Activate, CardId.Flair, () => Card.Location == CardLocation.Hand
                ? DefaultCheckWhetherBotCanSearch() : Enemy.GetFaceupMonsters().Any(c => !c.HasType(CardType.Link)));
            AddExecutor(ExecutorType.Activate, CardId.Rehearsal, RehearsalEffect);
            AddExecutor(ExecutorType.Activate, CardId.Matinee, () => ActivateDescription != Util.GetStringId(CardId.Matinee, 1)
                || DefaultCheckWhetherBotCanDraw());
            AddExecutor(ExecutorType.Activate, CardId.Malabarisme, () => Card.Location == CardLocation.Grave
                ? EnemyBoard() && Bot.GetMonsterCount() > 1 : Duel.Player == 0 ? Duel.GetCurrentChainCard() == null : Respond());
            AddExecutor(ExecutorType.Activate, CardId.Soiree, SoireeEffect);
            AddExecutor(ExecutorType.Activate, CardId.NewFace, () => ActivateDescription != Util.GetStringId(CardId.NewFace, 1)
                || Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Summon, CardId.Bianco);
            AddExecutor(ExecutorType.Summon, CardId.Cappello, () => Bot.GetMonsterCount() > 0 && !Hand(CardId.Bianco));
            AddExecutor(ExecutorType.Summon, CardId.Poissonniere, () => Searchable(CardId.Flair)
                && !Hand(CardId.Flair) && !Hand(CardId.Cappello) && !Field(CardId.Bianco));
            AddExecutor(ExecutorType.SpSummon, CardId.Kuriboh, LinkKuriboh);
            AddExecutor(ExecutorType.Activate, CardId.Kuriboh, () => Card.Location == CardLocation.MonsterZone
                && Enemy.BattlingMonster != null);
            AddExecutor(ExecutorType.SpellSet, CardId.Malabarisme, () => Field(CardId.Bianco)
                && !Bot.HasInSpellZone(CardId.Malabarisme) && DefaultSpellSet());
            FinishRoutes();
        }

        public override void OnChainSolved(int chainIndex)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && !Duel.IsCurrentSolvingChainNegated()
                && link.HasLocation(CardLocation.SpellZone)
                && (link.IsActivateCode(CardId.Malabarisme, CardId.Soiree)
                    || link.IsActivateCode(CardId.Matinee) && link.ActivateDescription == Util.GetStringId(CardId.Matinee, 0)))
                _deckEffectsLockedThrough = Duel.Turn + 1;
            base.OnChainSolved(chainIndex);
        }

        // A newly drawn Cappello should not take the release intended for Diabolo.
        private bool PreparingRitual()
        {
            return Field(CardId.Bianco) && Hand(CardId.Flair) && Grave(CardId.Rehearsal)
                && Duel.MainPhase != null && Duel.MainPhase.ActivableCards.Any(c => c != null
                    && (c.IsCode(CardId.Matinee) || c.IsCode(CardId.Rehearsal) && c.Location == CardLocation.Grave && Field(CardId.Diabolo)));
        }

        private bool CuisineEffect()
        {
            if (Duel.Player != 0 || !Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Duel.Turn > 1 && Bot.GetFaceupMonsters().Any(c => c.IsAttack());
            return (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && Duel.GetCurrentChainCard() == null && Live(CardId.Poissonniere) && Bot.HasInExtra(CardId.Couverture)
                && Searchable(CardId.Flair) && !Hand(CardId.Flair) && !Hand(CardId.Cappello)
                && !Field(CardId.Bianco) && (Hand(CardId.Poissonniere) || Duel.Turn > _deckEffectsLockedThrough);
        }

        private bool PoissonniereEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Extra)
                return true;
            if (Card.Location == CardLocation.SpellZone)
                return Bot.HasInMonstersZone(CardId.Flair, faceUp: true);
            return Card.Location == CardLocation.MonsterZone && Searchable(CardId.Flair);
        }

        private bool LinkKuriboh()
        {
            if (!Bot.HasInMonstersZone(CardId.Flair, faceUp: true) || Field(CardId.Kuriboh)) return false;
            ClientCard cook = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Poissonniere));
            // Cuisine restricts Link materials for this turn. Leave the Ritual on the field.
            // Keep the Ritual for a second Tribute Summon. Linkuriboh's monster
            // effect is unavailable under the restriction from Matinee or Malabarisme.
            if (cook == null)
                return !Field(CardId.Bianco) && !Hand(CardId.Bianco) && Duel.Turn > _deckEffectsLockedThrough;
            AI.SelectMaterials(new[] { cook });
            return true;
        }

        private bool SoireeEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Hand(CardId.Bianco);
            if (Respond() && Duel.LastChainTargets.Contains(Card)) return true;
            // Keep the two branches available until we can also use the graveyard
            // Tribute Summon. Choose between the search and extra bodies with the current field in view.
            if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return false;
            return Duel.Player == 1 || !Field(CardId.Bianco);
        }

        private bool FinaleEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return DefaultCheckWhetherBotCanSearch() && (Field(CardId.Cappello) || Field(CardId.Meteor)
                    || Field(CardId.Fiends) || Field(CardId.Diabolo) || Hand(CardId.Flair));
            return Enemy.GetFaceupMonsters().Any() || Enemy.GetSpells().Any(c => c.IsFaceup());
        }

        private bool RehearsalEffect()
        {
            if (Card.Location == CardLocation.Grave)
            {
                if (!Hand(CardId.Flair) || !Field(CardId.Bianco)) return false;
                if (Field(CardId.Diabolo)) return true;
                // Fiends has a Rank and cannot pay a Ritual's Level. Keep Meteor
                // for a Tribute Summon when Soiree is already available.
                if (Bot.HasInSpellZone(CardId.Soiree) && Field(CardId.Meteor)) return false;
                return (Field(CardId.Cappello) || Field(CardId.Meteor))
                    && (Duel.MainPhase == null
                        || !Duel.MainPhase.ActivableCards.Any(c => c != null && c.IsCode(CardId.Matinee)));
            }
            return Searchable(CardId.Bianco) && (Bot.Hand.Any(c => c.IsMonster()) || Bot.GetMonsterCount() > 0);
        }

        public override int OnSelectOption(IList<int> options)
        {
            // The tribute triggers have two branches. Match descriptions, since the
            // core removes an unavailable branch instead of reserving its index.
            int[] preferred =
            {
                Util.GetStringId(CardId.Poissonniere, 3), Util.GetStringId(CardId.Cappello, 3), Util.GetStringId(CardId.Fiends, 2),
                Util.GetStringId(CardId.Meteor, 2), Util.GetStringId(CardId.Diabolo, 2),
                Util.GetStringId(CardId.Flair, 3), Util.GetStringId(CardId.Soiree, Hand(CardId.Bianco) ? 2 : 3),
                Util.GetStringId(CardId.Bianco, Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() && !c.IsCode(CardId.Couverture)) ? 4 : 3)
            };
            foreach (int desc in preferred)
                if (options.Contains(desc)) return options.IndexOf(desc);
            return base.OnSelectOption(options);
        }

        public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
            int sum, int min, int max, int hint, bool exactEqual)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Rehearsal) && sum == 1 && !exactEqual
                && mandatoryCards.Count == 0)
                return Prefer(cards, 1, 1, CardId.Diabolo, CardId.Cappello, CardId.Meteor);
            return base.OnSelectSum(cards, mandatoryCards, sum, min, max, hint, exactEqual);
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            int[] triggers = { CardId.Meteor, Field(CardId.Matinee) ? CardId.Diabolo : CardId.Fiends, CardId.Diabolo, CardId.Fiends, CardId.Cappello, CardId.Flair };
            List<ClientCard> ordered = cards.Where(c => c.Controller == 0)
                .OrderBy(c => triggers.Contains(c.Id) ? Array.IndexOf(triggers, c.Id) : triggers.Length)
                .ThenBy(c => c.Attack).ToList();
            return AI.FindTributeSelection(ordered, min, max);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.Cuisine)
            {
                if (RouteLink().HasLocation(CardLocation.Grave))
                    return cards.Where(c => c.Controller == 0 && c.IsFaceup() && c.IsAttack())
                        .OrderByDescending(c => c.Attack).Take(min).ToList();
                // The first selection goes to our field, the second to the opponent.
                return hint == Util.GetStringId(CardId.Cuisine, 3) ? Prefer(cards, min, max, CardId.Couverture)
                    : Prefer(cards, min, max, CardId.Poissonniere, CardId.Couverture);
            }
            if (source == CardId.Poissonniere)
                return Prefer(cards, min, max, CardId.Flair);
            if (source == CardId.Cappello)
                return hint == HintMsg.ToGrave ? Prefer(cards, min, max, CardId.Finale, CardId.NewFace)
                    : Prefer(cards, min, max, CardId.Fiends, CardId.Meteor, CardId.Diabolo);
            if (source == CardId.Finale && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(CardId.Rehearsal) ? CardId.Bianco : CardId.Flair, CardId.Cappello, CardId.Bianco);
            if (source == CardId.Flair && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(CardId.Rehearsal) ? CardId.Cappello : CardId.Rehearsal, CardId.Malabarisme, CardId.Matinee);
            if (source == CardId.Flair && hint == HintMsg.Discard)
            {
                if (Bot.HasInMonstersZone(CardId.Poissonniere) && Hand(CardId.Rehearsal) && Bot.HasInExtra(CardId.Meteor)
                    && cards.Any(c => c.Controller == 0 && c.IsCode(CardId.Flair)))
                    return Prefer(cards, min, max, CardId.Flair);
                // With Fiends in play it can pay Rehearsal. Otherwise retain Flair
                // as the release in hand and pitch a duplicate or graveyard utility.
                List<ClientCard> costs = cards.Where(c => c.Controller == 0)
                    .OrderBy(c => c.IsCode(CardId.Rehearsal)).ThenBy(c => !Field(CardId.Fiends) && c.IsCode(CardId.Flair))
                    .ThenByDescending(c => c.IsCode(CardId.NewFace, CardId.Finale, CardId.Soiree))
                    .ThenByDescending(c => Bot.Hand.Count(h => h.Id == c.Id)).Take(min).ToList();
                return costs.Count == min ? costs : null;
            }
            if (source == CardId.Rehearsal && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, CardId.Bianco, Hand(CardId.Malabarisme) ? CardId.Matinee : CardId.Malabarisme, CardId.Soiree);
            if (source == CardId.Rehearsal && RouteLink().HasLocation(CardLocation.Grave))
                return Prefer(cards, min, max, CardId.Diabolo, CardId.Flair, CardId.Cappello, CardId.Meteor);
            if (source == CardId.Rehearsal && Bot.HasInMonstersZone(CardId.Poissonniere)
                && cards.Any(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.IsCode(CardId.Poissonniere)))
                return Prefer(cards, min, max, CardId.Poissonniere);
            // Keep Flair in hand for Rehearsal's Ritual effect when an extra monster
            // can pay the first release. Fiends and Poissonniere have better triggers.
            if (source == CardId.Rehearsal && Hand(CardId.Flair) && !Field(CardId.Fiends)
                && (hint == HintMsg.Release || hint == HintMsg.Tribute) && min == 1 && max >= 1)
            {
                ClientCard spare = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand
                    && c.IsMonster() && !c.IsCode(CardId.Flair, CardId.Bianco, CardId.Cappello))
                    .OrderByDescending(c => Bot.Hand.Count(h => h.Id == c.Id)).ThenBy(c => c.Attack).FirstOrDefault();
                if (spare != null) return new[] { spare };
            }
            if (source == CardId.Rehearsal || (source == CardId.Finale && hint != HintMsg.Destroy && hint != HintMsg.Discard))
                return Prefer(cards, min, max, CardId.Fiends, CardId.Cappello, CardId.Diabolo, CardId.Meteor, CardId.Flair);
            if (source == CardId.Fiends)
                return Prefer(cards, min, max, Field(CardId.Matinee) || Hand(CardId.Matinee) ? CardId.Malabarisme : CardId.Matinee, CardId.Rehearsal);
            if (source == CardId.Diabolo)
                return Prefer(cards, min, max, CardId.Soiree, CardId.Finale, CardId.NewFace);
            if (source == CardId.Matinee)
            {
                if (hint == HintMsg.Set) return Prefer(cards, min, max, CardId.Soiree, CardId.Finale, CardId.Malabarisme);
                // After Diabolo has set Soiree, prepare Meteor for the next Tribute Summon.
                if (Field(CardId.Bianco) && Grave(CardId.Diabolo) && Bot.HasInSpellZone(CardId.Soiree))
                    return Prefer(cards, min, max, CardId.Meteor, CardId.Fiends, CardId.Diabolo);
                return Prefer(cards, min, max, Field(CardId.Bianco) ? CardId.Diabolo : CardId.Flair, CardId.Fiends, CardId.Meteor);
            }
            if ((source == CardId.Malabarisme || source == CardId.Soiree) && hint == HintMsg.SpSummon)
            {
                int count = Math.Min(2, Math.Min(cards.Count, max));
                // SelectSubGroup offers one item at a time. Once the first
                // choice can stand, diversify the tribute types for Matinee.
                int second = Field(CardId.Matinee) || Bot.HasInSpellZone(CardId.Matinee) ? CardId.Diabolo : CardId.Fiends;
                if (min == 0)
                    return Prefer(cards, min, max, second, CardId.Diabolo, CardId.Fiends, CardId.Flair);
                // Without a Flair to recover, Diabolo and Fiends set both back-row pieces.
                if (source == CardId.Malabarisme && Hand(CardId.Bianco) && Grave(CardId.Rehearsal) && !Grave(CardId.Flair)
                    && !Hand(CardId.Flair) && !Bot.HasInSpellZone(CardId.Matinee) && !Hand(CardId.Matinee))
                    return Prefer(cards, Math.Max(min, count), max, CardId.Diabolo, CardId.Fiends, CardId.Meteor, CardId.Flair);
                return Prefer(cards, Math.Max(min, count), max, CardId.Meteor, second, CardId.Diabolo, CardId.Flair);
            }
            if (source == CardId.Meteor)
            {
                if (Field(CardId.Bianco) && Grave(CardId.Rehearsal) && Grave(CardId.Flair) && !Hand(CardId.Flair))
                    return Prefer(cards, min, max, CardId.Flair, CardId.Malabarisme, CardId.Rehearsal, CardId.Cappello);
                return Prefer(cards, min, max, CardId.Malabarisme, CardId.Rehearsal, CardId.Cappello, CardId.Flair);
            }
            if (source == CardId.Soiree || (source == CardId.Bianco && hint == HintMsg.Summon))
                return Prefer(cards, min, max, CardId.Bianco, CardId.Cappello);
            if (source == CardId.Bianco || source == CardId.Flair || source == CardId.Malabarisme
                || source == CardId.NewFace || source == CardId.Finale)
                return Threat(cards, min, max);
            return null;
        }
    }
}
