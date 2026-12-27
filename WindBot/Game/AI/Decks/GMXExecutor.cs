using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("GMX", "AI_GMX")]
    public class GMXExecutor : RouteExecutor
    {
        private const int Selande = 20049870;
        private const int Daneen = 29927283;
        private const int Squad = 39706423;
        private const int Partner = 2618725;
        private const int Chairman = 56034579;
        private const int Applied = 18795635;
        private const int Report = 38984832;
        private const int Misc = 38572779;
        private const int Raptor = 44335251;
        private const int Dig = 47325505;
        private const int Evolved = 1595137;
        private const int Allos = 56311997;
        private const int Velox = 82706696;
        private const int Comprex = 75191028;
        private const int Sheep = 50277355;
        private const int Princess = 2772337;
        private const int Wolf = 87871125;
        private const int Dolkka = 42752141;

        public GMXExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Dolkka, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, Velox, () => Ready() && EnemyBoard() && Bot.LifePoints > 2000);
            AddExecutor(ExecutorType.Activate, Comprex, () => Enemy.GetMonsterCount() >= Bot.GetMonsterCount());
            AddExecutor(ExecutorType.Activate, Selande, SelandeEffect);
            AddExecutor(ExecutorType.Activate, Evolved, Ready);
            AddExecutor(ExecutorType.Activate, Sheep, Ready);
            AddExecutor(ExecutorType.Activate, Wolf, Ready);
            AddExecutor(ExecutorType.Activate, Princess, () => Card.Location == CardLocation.Grave
                ? Enemy.GetMonsterCount() > 0 && (Field(Wolf) || Field(Selande) || Field(Evolved)) : Grave(Selande));
            AddExecutor(ExecutorType.Summon, Selande);
            AddExecutor(ExecutorType.Activate, Squad, Ready);
            AddExecutor(ExecutorType.Activate, Daneen, Ready);
            AddExecutor(ExecutorType.Activate, Dig, () => !Hand(Raptor) && !Field(Selande) && Searchable(Raptor));
            AddExecutor(ExecutorType.Summon, Raptor);
            AddExecutor(ExecutorType.Activate, Raptor, () => Ready() && (AI.SelectingEffectYn
                || ActivateDescription == Util.GetStringId(Raptor, 0)));
            AddExecutor(ExecutorType.Activate, Chairman, () => Card.Location == CardLocation.Hand
                ? !Hand(Applied) && CanExcavate() && DefaultCheckWhetherBotCanSearch() : Ready());
            AddExecutor(ExecutorType.SpSummon, Sheep, () => Hand(Applied) && CanExcavate()
                && !Field(Sheep) && LinkPair(Selande, Evolved));
            AddExecutor(ExecutorType.Activate, Applied, CanExcavate);
            AddExecutor(ExecutorType.SpSummon, Princess, () => Grave(Selande) && LinkPair(Sheep, Evolved));
            AddExecutor(ExecutorType.SpSummon, Wolf, () => LinkPair(Princess, Selande));
            AddExecutor(ExecutorType.Activate, Misc, MiscEffect);
            AddExecutor(ExecutorType.Activate, Partner, () => Card.Location != CardLocation.Hand
                || Hand(Daneen) || Grave(Selande) || Grave(Chairman) || !Field(Allos));
            AddExecutor(ExecutorType.Activate, Allos, () => Ready() && (AI.SelectingEffectYn
                || ActivateDescription == Util.GetStringId(Allos, 2) || Util.IsTurn1OrMain2() || Grave(Evolved)));
            AddExecutor(ExecutorType.SpSummon, Dolkka, MakeDolkka);
            AddExecutor(ExecutorType.Activate, Report, () => Card.Location == CardLocation.Grave
                ? DefaultCheckWhetherBotCanSearch() : Enemy.GetMonsterCount() > 0
                    && (Duel.Player == 0 || !Field(Velox) || DefaultOnBecomeTarget()));
            AddExecutor(ExecutorType.Summon, Squad);
            FinishRoutes();
        }

        private bool SelandeEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription != Util.GetStringId(Selande, 2)) return true;
            return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled()) && (Duel.Player == 0 || Respond());
        }

        private bool MiscEffect()
        {
            if (Card.Location == CardLocation.Hand)
                return Respond() || (Duel.Player == 0 && !Field(Daneen) && Live(Daneen)
                    && (Field(Raptor) || Field(Squad) || Hand(Squad)));
            return !Field(Daneen) && Bot.HasInDeck(Daneen);
        }

        private bool CanExcavate()
        {
            // The core reveals the materials. Leave a buffer against a long excavation.
            return Bot.LifePoints > 3200 && (Bot.HasInDeck(Daneen) || Bot.HasInDeck(Raptor) || Bot.HasInDeck(Misc))
                && (Bot.HasInDeck(Selande) || Bot.HasInDeck(Squad) || Bot.HasInDeck(Partner) || Bot.HasInDeck(Chairman));
        }

        private bool LinkPair(int first, int second)
        {
            ClientCard a = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == first);
            ClientCard b = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == second);
            if (a == null || b == null) return false;
            AI.SelectMaterials(new List<ClientCard> { a, b });
            return true;
        }

        private bool MakeDolkka()
        {
            List<ClientCard> dinosaurs = Bot.GetFaceupMonsters().Where(c => c.Level == 4 && c.HasRace(CardRace.Dinosaur))
                .OrderBy(c => c.Attack).Take(2).ToList();
            if (dinosaurs.Count != 2 || Field(Dolkka)) return false;
            AI.SelectMaterials(dinosaurs);
            return true;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == Selande)
            {
                if (hint == HintMsg.Disable) return Threat(cards, min, max);
                if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Daneen, Chairman);
                return Prefer(cards, min, max, Report, Applied);
            }
            if (source == Daneen && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(Squad) || Field(Squad) ? Partner : Squad, Chairman);
            if (source == Evolved)
                return Prefer(cards, min, max, Hand(Applied) ? Report : Applied, Report, Partner);
            if (source == Squad) return Prefer(cards, min, max, Squad);
            if (source == Applied || source == Report || source == Daneen)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, source == Daneen ? Evolved : source == Report || Field(Allos)
                        ? Velox : Allos, Allos, Velox, Comprex);
                return Prefer(cards, min, max, Daneen, Squad, Misc, Raptor, Chairman, Partner, Selande);
            }
            if (hint == HintMsg.Destroy || hint == HintMsg.Disable)
                return Threat(cards, min, max) ?? Prefer(cards, min, max, Wolf, Selande, Evolved);
            if (source == Dig) return Prefer(cards, min, max, Raptor, Misc, Daneen);
            if (source == Raptor) return Prefer(cards, min, max, Misc, Daneen);
            if (source == Misc) return Prefer(cards, min, max, hint == HintMsg.Remove ? Misc : Daneen);
            if (source == Partner || source == Princess || source == Wolf || source == Sheep)
                return Prefer(cards, min, max, Hand(Partner) && source == Partner ? Partner : Selande, Daneen, Misc, Chairman);
            if (source == Allos) return Prefer(cards, min, max, Evolved, Selande, Daneen, Raptor, Misc);
            return null;
        }
    }
}
