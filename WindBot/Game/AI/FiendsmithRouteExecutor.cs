using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI
{
    // Common LIGHT Fiend line in the Gem-Knight and Sacred Beast profiles.
    // The profile chooses which bodies it can afford to spend on the Links.
    public abstract class FiendsmithRouteExecutor : RouteExecutor
    {
        protected const int Moon = 71818935;
        protected const int Crimson = 28803166;
        protected const int Engraver = 60764609;
        protected const int Requiem = 2463794;
        protected const int Sequence = 49867899;
        protected const int Lacrima = 46640168;
        protected const int Caesar = 79559912;

        protected FiendsmithRouteExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
        }

        protected void AddFiendsmithRoutes(params int[] partners)
        {
            AddExecutor(ExecutorType.Activate, Caesar, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, Crimson, () => Ready() && (Card.Location != CardLocation.Grave
                || Duel.Player == 1 && (Grave(Requiem) || Grave(Sequence))));
            AddExecutor(ExecutorType.Activate, Requiem, () => Card.Location == CardLocation.MonsterZone
                && ActivateDescription == Util.GetStringId(Requiem, 0) && Live(Crimson));
            AddExecutor(ExecutorType.Activate, Sequence, () => Ready() && Card.Location == CardLocation.MonsterZone
                && ActivateDescription == Util.GetStringId(Sequence, 0));
            AddExecutor(ExecutorType.Activate, Lacrima, LacrimaEffect);
            AddExecutor(ExecutorType.SpSummon, Requiem, () => Live(Crimson) && (Spend(Moon)
                || Grave(Engraver) && !Field(Sequence) && Spend(Crimson)));
            AddExecutor(ExecutorType.SpSummon, Sequence, () => !Field(Sequence) && !Field(Caesar)
                && partners.Any(id => Spend(Crimson, id)));
            AddExecutor(ExecutorType.Activate, Engraver, EngraverEffect);
            AddExecutor(ExecutorType.SpSummon, Caesar, () => Spend(Lacrima, Engraver));
            AddExecutor(ExecutorType.Summon, Crimson, () => Bot.HasInDeck(Engraver));
        }

        protected bool Spend(params int[] ids)
        {
            List<ClientCard> available = Bot.GetFaceupMonsters().ToList();
            List<ClientCard> use = new List<ClientCard>();
            foreach (int id in ids)
            {
                ClientCard card = available.FirstOrDefault(c => c.Id == id);
                if (card == null) return false;
                use.Add(card);
                available.Remove(card);
            }
            AI.SelectMaterials(use);
            return true;
        }

        private bool EngraverEffect()
        {
            if (Card.Location != CardLocation.Grave || Field(Engraver)) return false;
            if (!Grave(Moon) && !Field(Lacrima) && !Field(Sequence)) return false;
            AI.SelectCard(Moon, Sequence, Requiem, Crimson);
            return true;
        }

        private bool LacrimaEffect()
        {
            if (Card.Location == CardLocation.Grave) return true;
            if (!Ready()) return false;
            AI.SelectCard(Engraver, Crimson);
            return true;
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.ActivateId == Lacrima && options.Contains(1152))
                return options.IndexOf(1152); // Special Summon instead of adding to hand.
            return base.OnSelectOption(options);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == Requiem) return Prefer(cards, min, max, Crimson, Engraver);
            if (source == Crimson) return Prefer(cards, min, max, Engraver, Requiem, Sequence);
            if (source == Sequence) return Prefer(cards, min, max, Lacrima, Requiem, Crimson, Moon, Engraver);
            if (source == Lacrima && hint == HintMsg.Target) return Prefer(cards, min, max, Engraver, Crimson);
            return base.SelectRoute(source, cards, min, max, hint, cancelable);
        }
    }
}
