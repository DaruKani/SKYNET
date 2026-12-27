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
        private const int Masquerena = 65741786;
        private const int LittleKnight = 29301450;
        private const int Shadow = 4731783;
        private const int Sprind = 72329844;
        private const int Crystal = 79531196;
        private const int Tract = 98567237;
        private const int Lurrie = 97651498;
        private bool _dispersionSearch;
        private ChainInfo _fusion;
        private int _firstMaterial;

        public GemKnightExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Masquerena, MasquerenaEffect);
            AddExecutor(ExecutorType.Activate, LittleKnight, () => Ready() &&
                (ActivateDescription == Util.GetStringId(LittleKnight, 1)
                    ? Respond() && Enemy.GetFaceupMonsters().Count > 0
                    : EnemyBoard() || Enemy.Graveyard.Count > 0));
            AddExecutor(ExecutorType.Activate, Shadow, ShadowEffect);
            AddExecutor(ExecutorType.Activate, Tract, () => Card.Location != CardLocation.Grave
                && Ready() && Searchable(Lurrie));
            AddExecutor(ExecutorType.Activate, Lurrie, () => Ready() && Card.Location == CardLocation.Grave);
            AddExecutor(ExecutorType.SpSummon, Requiem, () => Live(Crimson) && Spend(Lurrie));
            AddExecutor(ExecutorType.Activate, Engraver, EngraverExtension);
            AddExecutor(ExecutorType.SpSummon, Sequence, () => !Field(Sequence) && Field(Engraver) &&
                (Field(Nepyrim) && Spend(Engraver, Seraphinite) || Spend(Engraver, Crimson)));
            AddExecutor(ExecutorType.SpSummon, Sprind, () => Bot.HasInDeck(Crystal) && Grave(Tract)
                && Spend(Sequence, Lacrima));
            AddExecutor(ExecutorType.Activate, Sprind, () => Ready() && Bot.HasInDeck(Crystal));
            AddExecutor(ExecutorType.Activate, Crystal, () => Ready() && (Card.Location == CardLocation.Grave
                ? Grave(Lacrima) : Bot.HasInDeck(Nepyrim, Hollow)));
            AddExecutor(ExecutorType.Activate, Hollow, HollowEffect);
            AddExecutor(ExecutorType.Activate, Rose, () => Ready() && Respond() && EnemyBoard());
            AddExecutor(ExecutorType.Activate, Armadillo, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Nepyrim, NepyrimEffect);
            AddExecutor(ExecutorType.Activate, Quartz, () => Card.Location != CardLocation.Hand
                || !Field(Brilliant) && !Hand(Brilliant) && !Field(Moon) && !Field(Sequence));
            AddExecutor(ExecutorType.Activate, Lazuli, () => Ready() && Grave(Garnet));
            AddExecutor(ExecutorType.Summon, Armadillo);
            AddExecutor(ExecutorType.Summon, Nepyrim, () => !Field(Brilliant) || !Field(Rose) || Field(Caesar));
            AddExecutor(ExecutorType.Summon, Quartz, () => Field(Nepyrim) && Field(Phantom) && Field(Seraphinite));
            AddExecutor(ExecutorType.SpSummon, Phantom, MakePhantom);
            AddExecutor(ExecutorType.Activate, Phantom, PhantomEffect);
            AddExecutor(ExecutorType.Activate, Dispersion, Ready);
            AddExecutor(ExecutorType.Activate, Brilliant, () => Ready() && (Card.IsFacedown() || Card.Location == CardLocation.Hand
                || (Hand(Fusion) && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && !Field(Shadow))));
            AddExecutor(ExecutorType.SpSummon, Moon, () => Field(Phantom) && Live(Crimson) && !Field(Moon) && !Field(Sprind)
                && (Spend(Armadillo, Nepyrim) || Spend(Armadillo, Lazuli) || Spend(Armadillo, Seraphinite)
                    || Spend(Quartz, Nepyrim)));
            AddExecutor(ExecutorType.SpSummon, Masquerena, MakeMasquerena);
            AddExecutor(ExecutorType.SpSummon, Shadow, () => Field(Rose) && (Field(Caesar) && Spend(Sequence, Phantom)
                || Field(Sprind) && (Spend(Phantom, Crimson, Crystal) || Spend(Phantom, Crimson, Nepyrim))));
            AddFiendsmithRoutes(Seraphinite, Nepyrim, Armadillo);
            AddExecutor(ExecutorType.Activate, Fusion, FusionEffect);
            AddExecutor(ExecutorType.Summon, Garnet);
            FinishRoutes();
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _dispersionSearch = false;
        }

        public override void OnChainEnd()
        {
            _fusion = null;
            _firstMaterial = 0;
            base.OnChainEnd();
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                var phantom = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(Phantom, Sprind));
                if (phantom != null)
                {
                    int linked = phantom.GetLinkedZones() & Zones.MainMonsterZones;
                    int free = available & Zones.MainMonsterZones;
                    int preferred = (cardId == Armadillo && !Field(Sprind)) || cardId == Nepyrim || cardId == Engraver
                        ? free & linked : free & ~linked;
                    if (preferred != 0) return preferred;
                }
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        private bool MasquerenaEffect()
        {
            if (!Ready() || Duel.Player != 1 || !EnemyBoard() || !Bot.HasInExtra(LittleKnight)) return false;
            return Field(Sequence) || Field(Nepyrim) || Field(Hollow) || Field(Crystal);
        }

        public override IList<ClientCard> OnSelectLinkMaterial(IList<ClientCard> cards, int min, int max)
        {
            // I:P performs its Link Summon after the chain ends. Preserve the
            // two disruptions by using the monster that Shadow brought back.
            if (Duel.Player == 1 && Field(Masquerena))
                return Prefer(cards, min, max, Sequence, Crystal, Hollow, Nepyrim, Masquerena);
            return base.OnSelectLinkMaterial(cards, min, max);
        }

        private bool EngraverExtension()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand)
                return !Field(Sequence) && !Hand(Tract) && !Hand(Armadillo) && !Hand(Nepyrim) && !Hand(Dispersion)
                    && Searchable(Tract) && Bot.HasInDeck(Lurrie);
            if (Card.Location != CardLocation.Grave || Field(Engraver) || !Field(Crimson)) return false;
            if (!Grave(Moon) && !Grave(Lurrie)) return false;
            AI.SelectCard(Moon, Lurrie);
            return true;
        }

        private bool MakeMasquerena()
        {
            if (Field(Sequence) && Field(Phantom) && Field(Rose) && !Field(Caesar))
                return Spend(Crimson, Nepyrim) || Spend(Nepyrim, Nepyrim);
            if (Field(Caesar) || (Field(Sprind) && !Field(Phantom) && Field(Rose)))
                return Spend(Seraphinite, Nepyrim) || Spend(Seraphinite, Hollow) || Spend(Armadillo, Nepyrim)
                    || Spend(Nepyrim, Nepyrim);
            return false;
        }

        private bool ShadowEffect()
        {
            if (!Ready()) return false;
            if (Duel.Phase == DuelPhase.Standby)
                return Bot.Deck.Count > Bot.Graveyard.Where(c => c.IsMonster()).Select(c => c.Race).Distinct().Count();
            if (Duel.Player == 1) return EnemyBoard() && Duel.LastChainPlayer != 0 && Bot.Hand.Count > 0;
            return Duel.CurrentChain.Count == 0 && Hand(Fusion) &&
                ((Field(Masquerena) && Grave(Sequence)) || Grave(Nepyrim) || Grave(Crystal) || Grave(Hollow));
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
            if (!Hand(Garnet) && Spend(Hollow, Nepyrim)) return true;
            return Spend(Hollow, Armadillo) || Spend(Hollow, Nepyrim) || Spend(Armadillo, Nepyrim)
                || Spend(Garnet, Hollow) || Spend(Quartz, Nepyrim) || Spend(Garnet, Nepyrim);
        }

        private bool PhantomEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(Phantom, 0))
                return DefaultCheckWhetherBotCanSearch();
            if (Field(Sprind) && Field(Rose)) return false;
            if (Field(Nepyrim) && Field(Quartz)) return false;
            if (Field(Rose) && !Field(Caesar)) return false;
            return Bot.LifePoints > 1000 && !(Hand(Dispersion) && Grave(Fusion));
        }

        private bool FusionEffect()
        {
            if (Card.Location != CardLocation.Grave)
                return !Field(Shadow) && !Field(Caesar) && !Field(Masquerena) && !Field(Sprind) &&
                    (Bot.Hand.Count(c => c.IsCode(Garnet, Hollow, Nepyrim, Quartz, Lazuli)) >= 2 || !Field(Phantom));
            if (Grave(Phantom) && !Hand(Fusion))
            {
                AI.SelectCard(Phantom);
                return true;
            }
            if (Hand(Dispersion) || Hand(Fusion) || (!Grave(Garnet) && !Grave(Nepyrim) && !Grave(Quartz)
                && !(Field(Masquerena) && Grave(Seraphinite)))) return false;
            AI.SelectCard(Garnet, Nepyrim, Quartz, Seraphinite, Lazuli);
            return true;
        }

        public override int OnSelectOption(IList<int> options)
        {
            bool revive = Duel.Player == 0 || (Field(Masquerena) && Grave(Sequence) && Bot.HasInExtra(LittleKnight));
            int mode = options.IndexOf(Util.GetStringId(Shadow, revive ? 3 : 2));
            if (mode >= 0) return mode;
            int option = Util.GetStringId(Dispersion, Grave(Fusion) ? 1 : 2);
            if (options.Contains(option)) return options.IndexOf(option);
            return base.OnSelectOption(options);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == Masquerena && hint == HintMsg.SpSummon)
                return Prefer(cards, min, max, LittleKnight);
            if (source == Brilliant && cards.All(c => c.Location == CardLocation.Hand) && hint != HintMsg.FusionMaterial)
                return Prefer(cards, min, max, Fusion);
            if (source == Shadow)
            {
                if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                if (hint == HintMsg.SpSummon)
                    return Field(Masquerena) ? Prefer(cards, min, max, Sequence, Crystal, Hollow, Nepyrim)
                        : Prefer(cards, min, max, Crystal, Nepyrim, Hollow, Crimson, Engraver);
                if (hint == HintMsg.ToDeck) return Prefer(cards, min, max, Garnet, Lurrie, Crystal, Quartz, Lazuli, Fusion);
                if (cards.All(c => c.Location == CardLocation.Hand)) return Prefer(cards, min, max, Fusion, Garnet, Lazuli);
            }
            if (source == LittleKnight && hint == HintMsg.Remove)
                return Threat(cards, min, max) ?? Prefer(cards, min, max, LittleKnight);
            if (source == Tract) return Prefer(cards, min, max, Lurrie);
            if (source == Engraver && hint == HintMsg.AddToHand) return Prefer(cards, min, max, Tract);
            if (source == Sprind && hint == HintMsg.ToGrave) return Prefer(cards, min, max, Crystal);
            if (source == Crystal && hint == HintMsg.Remove) return Prefer(cards, min, max, Lacrima);
            if (source == Crystal && hint == HintMsg.ToGrave)
                return Field(Phantom) || Grave(Phantom) || Field(Rose) ? Prefer(cards, min, max, Hollow, Nepyrim)
                    : Prefer(cards, min, max, Nepyrim, Hollow);
            if (source == Sequence && hint == HintMsg.FusionMaterial && Grave(Tract))
                return Prefer(cards, min, max, Engraver, Requiem, Lurrie, Crimson);
            if (source == Quartz && hint == HintMsg.AddToHand)
                return !Field(Rose) && !_dispersionSearch ? Prefer(cards, min, max, Hollow, Nepyrim, Lazuli)
                    : Prefer(cards, min, max, Nepyrim, Hollow, Lazuli);
            if (source == Armadillo)
                return Prefer(cards, min, max, Hand(Hollow) || Field(Hollow) || Grave(Fusion) ? Nepyrim : Hollow,
                    Quartz, Garnet);
            if (source == Nepyrim && hint == HintMsg.ToGrave)
                return Prefer(cards, min, max, Hollow, Garnet, Lazuli, Fusion, _CardId.HarpiesFeatherDuster,
                    _CardId.EffectVeiler, _CardId.AshBlossom);
            if (source == Nepyrim && hint == HintMsg.Summon)
                return Prefer(cards, min, max, Armadillo, Nepyrim, Quartz, Garnet);
            if (source == Nepyrim && hint == HintMsg.AddToHand && _dispersionSearch && Field(Phantom))
                return Prefer(cards, min, max, Quartz, Hollow, Fusion);
            if ((source == Nepyrim || source == Phantom) && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(Dispersion) ? Hollow : Dispersion, Fusion, Nepyrim);
            if (source == Dispersion && hint == HintMsg.AddToHand)
            {
                _dispersionSearch = true;
                return Prefer(cards, min, max, Field(Armadillo) && !Hand(Hollow) ? Hollow : Armadillo, Nepyrim);
            }
            if (source == Dispersion || source == Fusion || source == Brilliant || source == Phantom)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, !Field(Sprind) && ((source == Dispersion || source == Brilliant) && !Field(Seraphinite)
                        || source == Phantom && Field(Rose))
                        ? Seraphinite : Rose, Master, Zirconia, Seraphinite);
                if (hint == HintMsg.FusionMaterial)
                {
                    ChainInfo link = RouteLink();
                    if (_fusion != link)
                    {
                        _fusion = link;
                        _firstMaterial = 0;
                    }
                    var pick = _firstMaterial == Nepyrim
                        ? Prefer(cards, min, max, source == Brilliant || (source == Dispersion && _dispersionSearch &&
                            !Field(Armadillo) && !Hand(Garnet)) ? Hollow : Quartz,
                            Quartz, Hollow, Lazuli, Garnet, Nepyrim)
                        : Prefer(cards, min, max, Nepyrim, Quartz, Lazuli, Garnet, Hollow, Armadillo);
                    if (pick != null && pick.Count > 0) _firstMaterial = pick[0].Id;
                    return pick;
                }
            }
            if (source == Rose && hint == HintMsg.Destroy) return Threat(cards, min, max);
            return base.SelectRoute(source, cards, min, max, hint, cancelable);
        }
    }
}
