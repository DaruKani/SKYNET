using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("GemKnight", "AI_GemKnight")]
    public class GemKnightExecutor : FiendsmithRouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Armadillo = 27004302; // Gem-Armadillo
            public const int Garnet = 91731841; // Gem-Knight Garnet
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int Hollow = 88225269; // Gem-Knight Hollowcore
            public const int Nepyrim = 51831560; // Gem-Knight Nepyrim
            public const int Quartz = 35622739; // Gem-Knight Quartz
            public const int Lurrie = 97651498; // Fabled Lurrie
            public const int Crystal = 79531196; // Crystal Rose
            public const int Lazuli = 81846636; // Gem-Knight Lazuli
            public const int LacrimaTheCrimsonTears = 28803166; // Lacrima the Crimson Tears
            public const int FiendsmithEngraver = 60764609; // Fiendsmith Engraver
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Fusion = 1264319; // Gem-Knight Fusion
            public const int Dispersion = 24220368; // Gem-Knight Dispersion
            public const int Tract = 98567237; // Fiendsmith's Tract
            public const int Brilliant = 7394770; // Brilliant Fusion
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Raigeki = 12580477; // Raigeki

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Phantom = 24484270; // Gem-Knight Phantom Quartz
            public const int Masquerena = 65741786; // I:P Masquerena
            public const int Seraphinite = 3113836; // Gem-Knight Seraphinite
            public const int Rose = 55610199; // Gem-Knight Lady Rose Diamond
            public const int Shadow = 4731783; // A Bao A Qu, the Lightless Shadow
            public const int Zirconia = 8692301; // Gem-Knight Zirconia
            public const int LittleKnight = 29301450; // S:P Little Knight
            public const int Master = 39512984; // Gem-Knight Master Diamond
            public const int Sprind = 72329844; // Spright Sprind
            public const int MoonOfTheClosedHeaven = 71818935; // Moon of the Closed Heaven
            public const int FiendsmithsRequiem = 2463794; // Fiendsmith's Requiem
            public const int FiendsmithsSequence = 49867899; // Fiendsmith's Sequence
            public const int FiendsmithsLacrima = 46640168; // Fiendsmith's Lacrima
            public const int DDDWaveHighKingCaesar = 79559912; // D/D/D Wave High King Caesar
        }

        private bool _dispersionSearch;
        private ChainInfo _fusion;
        private int _firstMaterial;

        public GemKnightExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Masquerena, MasquerenaEffect);
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, () => Ready() &&
                (ActivateDescription == Util.GetStringId(CardId.LittleKnight, 1)
                    ? Respond() && Enemy.GetFaceupMonsters().Count > 0
                    : EnemyBoard() || Enemy.Graveyard.Count > 0));
            AddExecutor(ExecutorType.Activate, CardId.Shadow, ShadowEffect);
            AddExecutor(ExecutorType.Activate, CardId.Tract, () => Card.Location != CardLocation.Grave
                && Ready() && Searchable(CardId.Lurrie));
            AddExecutor(ExecutorType.Activate, CardId.Lurrie, () => Ready() && Card.Location == CardLocation.Grave);
            AddExecutor(ExecutorType.SpSummon, Requiem, () => Live(Crimson) && Spend(CardId.Lurrie));
            AddExecutor(ExecutorType.Activate, Engraver, EngraverExtension);
            AddExecutor(ExecutorType.SpSummon, Sequence, () => !Field(Sequence) && Field(Engraver) &&
                (Field(CardId.Nepyrim) && Spend(Engraver, CardId.Seraphinite) || Spend(Engraver, Crimson)));
            AddExecutor(ExecutorType.SpSummon, CardId.Sprind, () => Bot.HasInDeck(CardId.Crystal) && Grave(CardId.Tract)
                && Spend(Sequence, Lacrima));
            AddExecutor(ExecutorType.Activate, CardId.Sprind, () => Ready() && Bot.HasInDeck(CardId.Crystal));
            AddExecutor(ExecutorType.Activate, CardId.Crystal, () => Ready() && (Card.Location == CardLocation.Grave
                ? Grave(Lacrima) : Bot.HasInDeck(CardId.Nepyrim, CardId.Hollow)));
            AddExecutor(ExecutorType.Activate, CardId.Hollow, HollowEffect);
            AddExecutor(ExecutorType.Activate, CardId.Rose, () => Ready() && Respond() && EnemyBoard());
            AddExecutor(ExecutorType.Activate, CardId.Armadillo, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Nepyrim, NepyrimEffect);
            AddExecutor(ExecutorType.Activate, CardId.Quartz, () => Card.Location != CardLocation.Hand
                || !Field(CardId.Brilliant) && !Hand(CardId.Brilliant) && !Field(Moon) && !Field(Sequence));
            AddExecutor(ExecutorType.Activate, CardId.Lazuli, () => Ready() && Grave(CardId.Garnet));
            AddExecutor(ExecutorType.Summon, CardId.Armadillo);
            AddExecutor(ExecutorType.Summon, CardId.Nepyrim, () => !Field(CardId.Brilliant) || !Field(CardId.Rose) || Field(Caesar));
            AddExecutor(ExecutorType.Summon, CardId.Quartz, () => Field(CardId.Nepyrim) && Field(CardId.Phantom) && Field(CardId.Seraphinite));
            AddExecutor(ExecutorType.SpSummon, CardId.Phantom, MakePhantom);
            AddExecutor(ExecutorType.Activate, CardId.Phantom, PhantomEffect);
            AddExecutor(ExecutorType.Activate, CardId.Dispersion, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Brilliant, () => Ready() && (Card.IsFacedown() || Card.Location == CardLocation.Hand
                || (Hand(CardId.Fusion) && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && !Field(CardId.Shadow))));
            AddExecutor(ExecutorType.SpSummon, Moon, () => Field(CardId.Phantom) && Live(Crimson) && !Field(Moon) && !Field(CardId.Sprind)
                && (Spend(CardId.Armadillo, CardId.Nepyrim) || Spend(CardId.Armadillo, CardId.Lazuli) || Spend(CardId.Armadillo, CardId.Seraphinite)
                    || Spend(CardId.Quartz, CardId.Nepyrim)));
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, MakeMasquerena);
            AddExecutor(ExecutorType.SpSummon, CardId.Shadow, () => Field(CardId.Rose) && (Field(Caesar) && Spend(Sequence, CardId.Phantom)
                || Field(CardId.Sprind) && (Spend(CardId.Phantom, Crimson, CardId.Crystal) || Spend(CardId.Phantom, Crimson, CardId.Nepyrim))));
            AddFiendsmithRoutes(CardId.Seraphinite, CardId.Nepyrim, CardId.Armadillo);
            AddExecutor(ExecutorType.Activate, CardId.Fusion, FusionEffect);
            AddExecutor(ExecutorType.Summon, CardId.Garnet);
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
                var phantom = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Phantom, CardId.Sprind));
                if (phantom != null)
                {
                    int linked = phantom.GetLinkedZones() & Zones.MainMonsterZones;
                    int free = available & Zones.MainMonsterZones;
                    int preferred = (cardId == CardId.Armadillo && !Field(CardId.Sprind)) || cardId == CardId.Nepyrim || cardId == Engraver
                        ? free & linked : free & ~linked;
                    if (preferred != 0) return preferred;
                }
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        private bool MasquerenaEffect()
        {
            if (!Ready() || Duel.Player != 1 || !EnemyBoard() || !Bot.HasInExtra(CardId.LittleKnight)) return false;
            return Field(Sequence) || Field(CardId.Nepyrim) || Field(CardId.Hollow) || Field(CardId.Crystal);
        }

        public override IList<ClientCard> OnSelectLinkMaterial(IList<ClientCard> cards, int min, int max)
        {
            // I:P performs its Link Summon after the chain ends. Preserve the
            // two disruptions by using the monster that Shadow brought back.
            if (Duel.Player == 1 && Field(CardId.Masquerena))
                return Prefer(cards, min, max, Sequence, CardId.Crystal, CardId.Hollow, CardId.Nepyrim, CardId.Masquerena);
            return base.OnSelectLinkMaterial(cards, min, max);
        }

        private bool EngraverExtension()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand)
                return !Field(Sequence) && !Hand(CardId.Tract) && !Hand(CardId.Armadillo) && !Hand(CardId.Nepyrim) && !Hand(CardId.Dispersion)
                    && Searchable(CardId.Tract) && Bot.HasInDeck(CardId.Lurrie);
            if (Card.Location != CardLocation.Grave || Field(Engraver) || !Field(Crimson)) return false;
            if (!Grave(Moon) && !Grave(CardId.Lurrie)) return false;
            AI.SelectCard(Moon, CardId.Lurrie);
            return true;
        }

        private bool MakeMasquerena()
        {
            if (Field(Sequence) && Field(CardId.Phantom) && Field(CardId.Rose) && !Field(Caesar))
                return Spend(Crimson, CardId.Nepyrim) || Spend(CardId.Nepyrim, CardId.Nepyrim);
            if (Field(Caesar) || (Field(CardId.Sprind) && !Field(CardId.Phantom) && Field(CardId.Rose)))
                return Spend(CardId.Seraphinite, CardId.Nepyrim) || Spend(CardId.Seraphinite, CardId.Hollow) || Spend(CardId.Armadillo, CardId.Nepyrim)
                    || Spend(CardId.Nepyrim, CardId.Nepyrim);
            return false;
        }

        private bool ShadowEffect()
        {
            if (!Ready()) return false;
            if (Duel.Phase == DuelPhase.Standby)
                return Bot.Deck.Count > Bot.Graveyard.Where(c => c.IsMonster()).Select(c => c.Race).Distinct().Count();
            if (Duel.Player == 1) return EnemyBoard() && Duel.LastChainPlayer != 0 && Bot.Hand.Count > 0;
            return Duel.CurrentChain.Count == 0 && Hand(CardId.Fusion) &&
                ((Field(CardId.Masquerena) && Grave(Sequence)) || Grave(CardId.Nepyrim) || Grave(CardId.Crystal) || Grave(CardId.Hollow));
        }

        private bool HollowEffect()
        {
            if (Card.Location == CardLocation.Grave) return Respond();
            if (Card.Location != CardLocation.Hand || Field(CardId.Hollow)) return false;
            AI.SelectCard(!Grave(CardId.Fusion) ? CardId.Fusion : CardId.Garnet, CardId.Garnet, CardId.Fusion);
            return true;
        }

        private bool NepyrimEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return Bot.Hand.Any(c => !c.IsCode(CardId.Dispersion, CardId.Armadillo));
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Nepyrim, 0))
                return Ready() && DefaultCheckWhetherBotCanSearch();
            return Ready() && (Hand(CardId.Armadillo) || Hand(CardId.Nepyrim) && Field(CardId.Armadillo) || Hand(CardId.Garnet) && !Hand(CardId.Dispersion) && !Field(CardId.Phantom));
        }

        private bool MakePhantom()
        {
            if (Field(CardId.Phantom)) return false;
            if (!Hand(CardId.Garnet) && Spend(CardId.Hollow, CardId.Nepyrim)) return true;
            return Spend(CardId.Hollow, CardId.Armadillo) || Spend(CardId.Hollow, CardId.Nepyrim) || Spend(CardId.Armadillo, CardId.Nepyrim)
                || Spend(CardId.Garnet, CardId.Hollow) || Spend(CardId.Quartz, CardId.Nepyrim) || Spend(CardId.Garnet, CardId.Nepyrim);
        }

        private bool PhantomEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Phantom, 0))
                return DefaultCheckWhetherBotCanSearch();
            if (Field(CardId.Sprind) && Field(CardId.Rose)) return false;
            if (Field(CardId.Nepyrim) && Field(CardId.Quartz)) return false;
            if (Field(CardId.Rose) && !Field(Caesar)) return false;
            return Bot.LifePoints > 1000 && !(Hand(CardId.Dispersion) && Grave(CardId.Fusion));
        }

        private bool FusionEffect()
        {
            if (Card.Location != CardLocation.Grave)
                return !Field(CardId.Shadow) && !Field(Caesar) && !Field(CardId.Masquerena) && !Field(CardId.Sprind) &&
                    (Bot.Hand.Count(c => c.IsCode(CardId.Garnet, CardId.Hollow, CardId.Nepyrim, CardId.Quartz, CardId.Lazuli)) >= 2 || !Field(CardId.Phantom));
            if (Grave(CardId.Phantom) && !Hand(CardId.Fusion))
            {
                AI.SelectCard(CardId.Phantom);
                return true;
            }
            if (Hand(CardId.Dispersion) || Hand(CardId.Fusion) || (!Grave(CardId.Garnet) && !Grave(CardId.Nepyrim) && !Grave(CardId.Quartz)
                && !(Field(CardId.Masquerena) && Grave(CardId.Seraphinite)))) return false;
            AI.SelectCard(CardId.Garnet, CardId.Nepyrim, CardId.Quartz, CardId.Seraphinite, CardId.Lazuli);
            return true;
        }

        public override int OnSelectOption(IList<int> options)
        {
            bool revive = Duel.Player == 0 || (Field(CardId.Masquerena) && Grave(Sequence) && Bot.HasInExtra(CardId.LittleKnight));
            int mode = options.IndexOf(Util.GetStringId(CardId.Shadow, revive ? 3 : 2));
            if (mode >= 0) return mode;
            int option = Util.GetStringId(CardId.Dispersion, Grave(CardId.Fusion) ? 1 : 2);
            if (options.Contains(option)) return options.IndexOf(option);
            return base.OnSelectOption(options);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.Masquerena && hint == HintMsg.SpSummon)
                return Prefer(cards, min, max, CardId.LittleKnight);
            if (source == CardId.Brilliant && cards.All(c => c.Location == CardLocation.Hand) && hint != HintMsg.FusionMaterial)
                return Prefer(cards, min, max, CardId.Fusion);
            if (source == CardId.Shadow)
            {
                if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                if (hint == HintMsg.SpSummon)
                    return Field(CardId.Masquerena) ? Prefer(cards, min, max, Sequence, CardId.Crystal, CardId.Hollow, CardId.Nepyrim)
                        : Prefer(cards, min, max, CardId.Crystal, CardId.Nepyrim, CardId.Hollow, Crimson, Engraver);
                if (hint == HintMsg.ToDeck) return Prefer(cards, min, max, CardId.Garnet, CardId.Lurrie, CardId.Crystal, CardId.Quartz, CardId.Lazuli, CardId.Fusion);
                if (cards.All(c => c.Location == CardLocation.Hand)) return Prefer(cards, min, max, CardId.Fusion, CardId.Garnet, CardId.Lazuli);
            }
            if (source == CardId.LittleKnight && hint == HintMsg.Remove)
                return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.LittleKnight);
            if (source == CardId.Tract) return Prefer(cards, min, max, CardId.Lurrie);
            if (source == Engraver && hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Tract);
            if (source == CardId.Sprind && hint == HintMsg.ToGrave) return Prefer(cards, min, max, CardId.Crystal);
            if (source == CardId.Crystal && hint == HintMsg.Remove) return Prefer(cards, min, max, Lacrima);
            if (source == CardId.Crystal && hint == HintMsg.ToGrave)
                return Field(CardId.Phantom) || Grave(CardId.Phantom) || Field(CardId.Rose) ? Prefer(cards, min, max, CardId.Hollow, CardId.Nepyrim)
                    : Prefer(cards, min, max, CardId.Nepyrim, CardId.Hollow);
            if (source == Sequence && hint == HintMsg.FusionMaterial && Grave(CardId.Tract))
                return Prefer(cards, min, max, Engraver, Requiem, CardId.Lurrie, Crimson);
            if (source == CardId.Quartz && hint == HintMsg.AddToHand)
                return !Field(CardId.Rose) && !_dispersionSearch ? Prefer(cards, min, max, CardId.Hollow, CardId.Nepyrim, CardId.Lazuli)
                    : Prefer(cards, min, max, CardId.Nepyrim, CardId.Hollow, CardId.Lazuli);
            if (source == CardId.Armadillo)
                return Prefer(cards, min, max, Hand(CardId.Hollow) || Field(CardId.Hollow) || Grave(CardId.Fusion) ? CardId.Nepyrim : CardId.Hollow,
                    CardId.Quartz, CardId.Garnet);
            if (source == CardId.Nepyrim && hint == HintMsg.ToGrave)
                return Prefer(cards, min, max, CardId.Hollow, CardId.Garnet, CardId.Lazuli, CardId.Fusion, _CardId.HarpiesFeatherDuster,
                    _CardId.EffectVeiler, _CardId.AshBlossom);
            if (source == CardId.Nepyrim && hint == HintMsg.Summon)
                return Prefer(cards, min, max, CardId.Armadillo, CardId.Nepyrim, CardId.Quartz, CardId.Garnet);
            if (source == CardId.Nepyrim && hint == HintMsg.AddToHand && _dispersionSearch && Field(CardId.Phantom))
                return Prefer(cards, min, max, CardId.Quartz, CardId.Hollow, CardId.Fusion);
            if ((source == CardId.Nepyrim || source == CardId.Phantom) && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(CardId.Dispersion) ? CardId.Hollow : CardId.Dispersion, CardId.Fusion, CardId.Nepyrim);
            if (source == CardId.Dispersion && hint == HintMsg.AddToHand)
            {
                _dispersionSearch = true;
                return Prefer(cards, min, max, Field(CardId.Armadillo) && !Hand(CardId.Hollow) ? CardId.Hollow : CardId.Armadillo, CardId.Nepyrim);
            }
            if (source == CardId.Dispersion || source == CardId.Fusion || source == CardId.Brilliant || source == CardId.Phantom)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, !Field(CardId.Sprind) && ((source == CardId.Dispersion || source == CardId.Brilliant) && !Field(CardId.Seraphinite)
                        || source == CardId.Phantom && Field(CardId.Rose))
                        ? CardId.Seraphinite : CardId.Rose, CardId.Master, CardId.Zirconia, CardId.Seraphinite);
                if (hint == HintMsg.FusionMaterial)
                {
                    ChainInfo link = RouteLink();
                    if (_fusion != link)
                    {
                        _fusion = link;
                        _firstMaterial = 0;
                    }
                    var pick = _firstMaterial == CardId.Nepyrim
                        ? Prefer(cards, min, max, source == CardId.Brilliant || (source == CardId.Dispersion && _dispersionSearch &&
                            !Field(CardId.Armadillo) && !Hand(CardId.Garnet)) ? CardId.Hollow : CardId.Quartz,
                            CardId.Quartz, CardId.Hollow, CardId.Lazuli, CardId.Garnet, CardId.Nepyrim)
                        : Prefer(cards, min, max, CardId.Nepyrim, CardId.Quartz, CardId.Lazuli, CardId.Garnet, CardId.Hollow, CardId.Armadillo);
                    if (pick != null && pick.Count > 0) _firstMaterial = pick[0].Id;
                    return pick;
                }
            }
            if (source == CardId.Rose && hint == HintMsg.Destroy) return Threat(cards, min, max);
            return base.SelectRoute(source, cards, min, max, hint, cancelable);
        }
    }
}
