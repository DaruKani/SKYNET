using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("GemKnight", "AI_GemKnight")]
    public class GemKnightExecutor : FiendsmithRouteExecutor
    {
        private const int Armadillo = 27004302;
        private const int Garnet = 91731841;
        private const int Hollow = 88225269;
        private const int Fusion = 1264319;
        private const int Dispersion = 24220368;
        private const int Nepyrim = 51831560;
        private const int Quartz = 35622739;
        private const int Lazuli = 81846636;
        private const int Brilliant = 7394770;
        private const int Phantom = 24484270;
        private const int Seraphinite = 3113836;
        private const int Rose = 55610199;
        private const int Zirconia = 8692301;
        private const int Master = 39512984;
        private const int Citrine = 67985943;

        public GemKnightExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Hollow, HollowEffect);
            AddExecutor(ExecutorType.Activate, Rose, () => Ready() && Respond() && EnemyBoard());
            AddExecutor(ExecutorType.Activate, Armadillo, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Nepyrim, NepyrimEffect);
            AddExecutor(ExecutorType.Activate, Quartz, () => Card.Location != CardLocation.Hand
                || !Field(Brilliant) && !Hand(Brilliant) && !Field(Moon) && !Field(Sequence));
            AddExecutor(ExecutorType.Activate, Lazuli);
            AddExecutor(ExecutorType.Summon, Armadillo);
            AddExecutor(ExecutorType.Summon, Nepyrim);
            AddExecutor(ExecutorType.SpSummon, Phantom, MakePhantom);
            AddExecutor(ExecutorType.Activate, Phantom, PhantomEffect);
            AddExecutor(ExecutorType.Activate, Dispersion);
            AddExecutor(ExecutorType.Activate, Brilliant, () => !Card.IsFaceup() || Card.Location == CardLocation.Hand
                || Hand(Fusion));
            AddExecutor(ExecutorType.SpSummon, Moon, () => Field(Phantom) && Live(Crimson) && !Field(Moon)
                && (Spend(Armadillo, Nepyrim) || Spend(Armadillo, Lazuli)));
            AddFiendsmithRoutes(Seraphinite, Nepyrim, Armadillo);
            AddExecutor(ExecutorType.Activate, Fusion, FusionEffect);
            AddExecutor(ExecutorType.Summon, Garnet);
            FinishRoutes();
        }

        private bool HollowEffect()
        {
            if (Card.Location == CardLocation.Grave) return Respond();
            if (Card.Location != CardLocation.Hand || Field(Hollow)) return false;
            AI.SelectCard(!Grave(Fusion) ? Fusion : Garnet, Garnet, Fusion);
            return true;
        }

        private bool NepyrimEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return Bot.Hand.Any(c => !c.IsCode(Dispersion, Armadillo));
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(Nepyrim, 0))
                return Ready() && DefaultCheckWhetherBotCanSearch();
            return Ready() && (Hand(Armadillo) || Hand(Nepyrim) && Field(Armadillo) || Hand(Garnet) && !Hand(Dispersion) && !Field(Phantom));
        }

        private bool MakePhantom()
        {
            if (Field(Phantom)) return false;
            return Spend(Hollow, Armadillo) || Spend(Hollow, Nepyrim) || Spend(Armadillo, Nepyrim)
                || Spend(Garnet, Hollow) || Spend(Quartz, Nepyrim) || Spend(Garnet, Nepyrim);
        }

        private bool PhantomEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(Phantom, 0))
                return DefaultCheckWhetherBotCanSearch();
            return Bot.LifePoints > 1000 && !(Hand(Dispersion) && Grave(Fusion));
        }

        private bool FusionEffect()
        {
            if (Card.Location != CardLocation.Grave)
                return Bot.Hand.Count(c => c.IsCode(Garnet, Hollow, Nepyrim, Quartz, Lazuli)) >= 2 || !Field(Phantom);
            if (Hand(Dispersion) || Hand(Fusion) || !Grave(Garnet) && !Grave(Nepyrim) && !Grave(Quartz)) return false;
            AI.SelectCard(Garnet, Nepyrim, Quartz, Lazuli);
            return true;
        }

        public override int OnSelectOption(IList<int> options)
        {
            int option = Util.GetStringId(Dispersion, Grave(Fusion) ? 1 : 2);
            if (options.Contains(option)) return options.IndexOf(option);
            return base.OnSelectOption(options);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == Armadillo)
                return Prefer(cards, min, max, Hand(Hollow) || Field(Hollow) || Grave(Fusion) ? Nepyrim : Hollow,
                    Quartz, Garnet);
            if (source == Nepyrim && hint == HintMsg.ToGrave)
                return Prefer(cards, min, max, Garnet, Lazuli, Fusion, _CardId.EffectVeiler, _CardId.AshBlossom);
            if (source == Nepyrim && hint == HintMsg.Summon)
                return Prefer(cards, min, max, Armadillo, Nepyrim, Garnet);
            if ((source == Nepyrim || source == Phantom) && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(Dispersion) ? Hollow : Dispersion, Fusion, Nepyrim);
            if (source == Dispersion && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Field(Armadillo) && !Hand(Hollow) ? Hollow : Armadillo, Nepyrim);
            if (source == Dispersion || source == Fusion || source == Brilliant || source == Phantom)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, (source == Dispersion || source == Brilliant) && !Field(Seraphinite)
                        ? Seraphinite : Rose, Master, Zirconia, Citrine, Seraphinite);
                if (hint == HintMsg.FusionMaterial)
                    return Prefer(cards, min, max, Nepyrim, Quartz, Lazuli, Garnet, Hollow, Armadillo);
            }
            if (source == Rose && hint == HintMsg.Destroy) return Threat(cards, min, max);
            return base.SelectRoute(source, cards, min, max, hint, cancelable);
        }
    }
}
