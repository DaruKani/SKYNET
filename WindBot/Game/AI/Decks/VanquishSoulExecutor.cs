using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("VanquishSoul", "AI_VanquishSoul")]
    public class VanquishSoulExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Razen = 29302858; // Vanquish Soul Razen
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int Mad = 29280200; // Vanquish Soul Dr. Mad Love
            public const int Sue = 93156774; // Vanquish Soul Hollie Sue
            public const int Jiao = 9091064; // Vanquish Soul Jiaolong
            public const int Borger = 92895501; // Vanquish Soul Heavy Borger
            public const int Caesar = 91073013; // Vanquish Soul Caesar Valius
            public const int Pantera = 66401502; // Vanquish Soul Pantera
            public const int Crow = 24508238; // D.D. Crow

            // Spell Cards
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Start = 35550352; // Vanquish Soul, Start!
            public const int Stake = 54562327; // Stake your Soul!
            public const int Continue = 27345070; // Vanquish Soul - Continue?
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Raigeki = 12580477; // Raigeki
            public const int Terraforming = 73628505; // Terraforming

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence
            public const int Snow = 60883493; // Vanquish Soul Snow Devil

            // Extra Deck
            public const int Rock = 28168628; // Rock of the Vanquisher
            public const int Rocks = 77894049; // Vanquish Soul Rocks
            public const int Castel = 82633039; // Castel, the Skyblaster Musketeer
            public const int Exciton = 46772449; // Evilswarm Exciton Knight
            public const int Utopia = 84013237; // Number 39: Utopia
            public const int Lightning = 56832966; // Number S39: Utopia the Lightning
            public const int Dweller = 21044178; // Abyss Dweller
        }

        private static readonly int[] Starters = { CardId.Razen, CardId.Mad, CardId.Pantera };

        public VanquishSoulExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Crow, CrowEffect);
            AddExecutor(ExecutorType.Activate, CardId.Razen, RazenEffect);
            AddExecutor(ExecutorType.Activate, CardId.Mad, MadEffect);
            AddExecutor(ExecutorType.Activate, CardId.Jiao, JiaoEffect);
            AddExecutor(ExecutorType.Activate, CardId.Sue, SueEffect);
            AddExecutor(ExecutorType.Activate, CardId.Caesar, CaesarEffect);
            AddExecutor(ExecutorType.Activate, CardId.Borger, BorgerEffect);
            AddExecutor(ExecutorType.Activate, CardId.Rock, RockEffect);
            AddExecutor(ExecutorType.Activate, CardId.Snow, SnowEffect);
            AddExecutor(ExecutorType.Activate, CardId.Start, StartEffect);
            AddExecutor(ExecutorType.Activate, CardId.Stake, () => !Field(CardId.Razen) || !Field(CardId.Mad));
            AddExecutor(ExecutorType.Activate, CardId.Continue, () => Bot.LifePoints > 500 && !Respond());
            AddExecutor(ExecutorType.Activate, CardId.Pantera, () => Card.Location == CardLocation.Hand
                || (Hand(CardId.Jiao) && Duel.Player == 0) || Enemy.BattlingMonster != null);
            AddExecutor(ExecutorType.Summon, CardId.Mad, () => Field(CardId.Jiao) && !Field(CardId.Mad) && !Field(CardId.Start));
            AddExecutor(ExecutorType.Summon, CardId.Razen, () => !Field(CardId.Razen));
            AddExecutor(ExecutorType.Summon, CardId.Mad, () => !Field(CardId.Mad));
            AddExecutor(ExecutorType.Summon, CardId.Pantera);
            AddExecutor(ExecutorType.SpSummon, CardId.Rock, LinkStarter);
            AddExecutor(ExecutorType.Activate, CardId.Rocks, () => Ready() && EnemyBoard());
            AddExecutor(ExecutorType.SpSummon, CardId.Rocks, () => Duel.Phase == DuelPhase.Main2 && !Field(CardId.Rocks)
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Rock, CardId.Pantera)));
            AddExecutor(ExecutorType.Activate, CardId.Castel, DefaultCastelTheSkyblasterMusketeerEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Castel, () => DefaultCastelTheSkyblasterMusketeerSummon() && Pair(4, CardId.Mad, CardId.Pantera));
            AddExecutor(ExecutorType.SpSummon, CardId.Exciton, () => DefaultEvilswarmExcitonKnightSummon() && Pair(4));
            AddExecutor(ExecutorType.Activate, CardId.Exciton, DefaultEvilswarmExcitonKnightEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Utopia, () => DefaultNumberS39UtopiaTheLightningSummon() && Pair(4));
            AddExecutor(ExecutorType.SpSummon, CardId.Lightning);
            AddExecutor(ExecutorType.Activate, CardId.Lightning, DefaultNumberS39UtopiaTheLightningEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Dweller, () => Util.IsTurn1OrMain2() && !Field(CardId.Dweller) && Pair(4, CardId.Mad, CardId.Pantera));
            AddExecutor(ExecutorType.Activate, CardId.Dweller, () => Duel.Player == 1 && Duel.LastChainPlayer != 0);
            FinishRoutes();
        }

        private int RevealCount(CardAttribute attribute)
        {
            return Bot.Hand.Count(c => c.HasAttribute(attribute));
        }

        private bool Offset(int offset)
        {
            return ActivateDescription == Util.GetStringId(Card.Id, offset);
        }

        private bool CrowEffect()
        {
            // Keep the DARK reveal unless a live chain depends on a card in their GY.
            if (!Respond()) return false;
            ClientCard target = Duel.LastChainTargets.FirstOrDefault(c => c.Controller == 1
                && c.Location == CardLocation.Grave && Enemy.Graveyard.Contains(c));
            if (target == null && Enemy.Graveyard.Contains(Duel.GetCurrentChainCard()))
                target = Duel.GetCurrentChainCard();
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool RazenEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || Offset(0)) return DefaultCheckWhetherBotCanSearch();
            if (Offset(1)) return Hand(CardId.Jiao) || DefaultOnBecomeTarget();
            return Offset(2) && Card.Sequence >= 0 && Card.Sequence < 5
                && Enemy.MonsterZone[4 - Card.Sequence] != null;
        }

        private bool MadEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || Offset(0)) return DefaultCheckWhetherBotCanSearch();
            if (Offset(2)) return Enemy.GetFaceupMonsters().Any(c => !c.HasType(CardType.Link)
                && !Bot.GetFaceupMonsters().Any(own => !own.HasType(CardType.Link) && own.Defense < c.Defense));
            return Offset(1) && (Enemy.BattlingMonster != null || Hand(CardId.Jiao));
        }

        private bool JiaoEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand)
            {
                // Rock can recover Mad Love for the DARK reveal. Keep our only FIRE
                // until Sue can reveal both and summon Razen from the Deck.
                return !(Duel.Player == 0 && Field(CardId.Sue) && Field(CardId.Mad) &&
                    !Field(CardId.Rock) && Bot.HasInExtra(CardId.Rock) && Bot.HasInDeck(CardId.Razen) &&
                    RevealCount(CardAttribute.Fire) == 1);
            }
            if (Offset(2)) return DefaultCheckWhetherBotCanSearch();
            return Offset(1) && Enemy.BattlingMonster != null && Enemy.BattlingMonster.IsAttack();
        }

        private bool SueEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand) return true;
            if (Offset(2)) return !Field(CardId.Mad) || !Field(CardId.Razen);
            return Offset(1) && Enemy.GetFaceupMonsters().Any() && (Duel.Player == 0 || Respond());
        }

        private bool TagOut(bool requireEnemyBoard)
        {
            if (!Respond())
                return (!requireEnemyBoard || EnemyBoard()) && Duel.Player == 0 && Field(CardId.Rock)
                    && (Field(CardId.Pantera) || Field(CardId.Mad) || Field(CardId.Razen));

            // Both tag-outs target at activation, before their own link is recorded.
            // Prefer the threatened copy only if the server offers it for this tag-out.
            var targets = Duel.CurrentChainInfo.LastOrDefault()?.Targets ?? Duel.LastChainTargets;
            var threatened = targets.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                && c.IsFaceup()).ToList();
            if (threatened.Count > 0) AI.SelectCard(threatened);
            return true;
        }

        private bool CaesarEffect()
        {
            if (Card.Location == CardLocation.Hand) return TagOut(requireEnemyBoard: true);
            return Ready() && (Offset(1) ? Respond() && DefaultOnBecomeTarget() : Offset(2) && EnemyBoard());
        }

        private bool BorgerEffect()
        {
            if (Card.Location == CardLocation.Hand) return TagOut(requireEnemyBoard: false);
            return Ready() && (Offset(1) ? DefaultCheckWhetherBotCanDraw() && Enemy.LifePoints > 1500
                : Offset(2) && (Enemy.LifePoints <= 1500 || !DefaultCheckWhetherBotCanDraw()
                    || RevealCount(CardAttribute.Dark) == 0));
        }

        private bool RockEffect()
        {
            if (!Ready()) return false;
            if (Hand(CardId.Razen) && Grave(CardId.Mad) && !Field(CardId.Razen) && !Hand(CardId.Sue)) return Offset(0);
            if (Offset(1)) return Grave(CardId.Razen) || Grave(CardId.Mad) || Grave(CardId.Sue);
            return Offset(0) && (!Grave(CardId.Razen) && !Grave(CardId.Mad) || Duel.Player == 1);
        }

        private bool LinkStarter()
        {
            if (Field(CardId.Rock)) return false;
            ClientCard starter = Bot.GetFaceupMonsters().Where(c => Starters.Contains(c.Id))
                .OrderByDescending(c => c.Id == CardId.Razen).FirstOrDefault();
            if (starter == null || (!Hand(CardId.Sue) && !Field(CardId.Jiao) && !Hand(CardId.Borger)
                && !Util.IsTurn1OrMain2() && !starter.IsDisabled())) return false;
            AI.SelectMaterials(starter);
            return true;
        }

        private bool StartEffect()
        {
            if (Card.Location == CardLocation.Hand) return !Field(CardId.Start);
            if (Offset(0) && Field(CardId.Jiao) && Field(CardId.Mad))
                AI.SelectCard(CardId.Jiao); // A FIRE target leaves the DARK Borger eligible.
            return true;
        }

        private bool SnowEffect()
        {
            int types = Bot.Hand.Where(c => c.HasAttribute(CardAttribute.Fire | CardAttribute.Dark | CardAttribute.Earth))
                .Select(c => c.Attribute).Distinct().Count();
            return Enemy.LifePoints <= (types == 3 ? 1800 : types == 2 ? 1000 : 400)
                || (types == 3 && Enemy.GetMonsterCount() > 0) || (Respond() && types >= 2 && DefaultOnBecomeTarget());
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Snow, 2)) return Enemy.GetMonsterCount() > 0;
            return base.OnSelectYesNo(desc);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.Stake && hint == HintMsg.Confirm)
                return Prefer(cards, min, max, _CardId.AshBlossom, CardId.Crow, CardId.Jiao, CardId.Borger, CardId.Mad, CardId.Razen);
            if (source == CardId.Razen && hint == HintMsg.AddToHand)
            {
                if (Field(CardId.Start) && Field(CardId.Rock) && !Hand(CardId.Borger)) return Prefer(cards, min, max, CardId.Borger, CardId.Jiao, CardId.Caesar);
                bool twoFires = RevealCount(CardAttribute.Fire) > 0 && !Field(CardId.Jiao) && !Hand(CardId.Jiao);
                return Prefer(cards, min, max, twoFires ? CardId.Jiao : !Hand(CardId.Sue) && !Field(CardId.Sue) ? CardId.Sue : CardId.Borger,
                    CardId.Mad, CardId.Caesar, CardId.Pantera);
            }
            if (source == CardId.Jiao && hint == HintMsg.AddToHand && Field(CardId.Borger) && !Field(CardId.Sue) && !Hand(CardId.Sue))
                return Prefer(cards, min, max, CardId.Sue, CardId.Caesar, CardId.Mad);
            if (source == CardId.Jiao && hint == HintMsg.AddToHand && Grave(CardId.Stake) && !Field(CardId.Start) && !Hand(CardId.Mad))
                return Prefer(cards, min, max, CardId.Mad, CardId.Start);
            if ((source == CardId.Mad || source == CardId.Jiao) && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, !Field(CardId.Start) && !Hand(CardId.Start) ? CardId.Start : source == CardId.Mad ? CardId.Snow : CardId.Borger,
                    CardId.Sue, CardId.Caesar, CardId.Snow, CardId.Continue);
            if (source == CardId.Start)
            {
                if (hint == HintMsg.Set) return Prefer(cards, min, max, CardId.Snow);
                if (hint == HintMsg.Target) return Prefer(cards, min, max, CardId.Jiao, CardId.Razen, CardId.Mad, CardId.Sue);
                if (hint == HintMsg.AddToHand)
                {
                    if (Field(CardId.Mad) && Field(CardId.Jiao) && !Hand(CardId.Borger))
                        return Prefer(cards, min, max, CardId.Borger, CardId.Sue, CardId.Caesar);
                    if (Field(CardId.Mad) && !Field(CardId.Razen) && RevealCount(CardAttribute.Fire) == 0)
                        return Prefer(cards, min, max, CardId.Razen, CardId.Sue, CardId.Jiao);
                    return Prefer(cards, min, max, !Hand(CardId.Sue) && !Field(CardId.Sue) ? CardId.Sue : CardId.Caesar, CardId.Borger, CardId.Razen, CardId.Jiao);
                }
            }
            if (source == CardId.Sue && hint == HintMsg.SpSummon && Field(CardId.Rock) && Field(CardId.Mad) && Field(CardId.Start))
                return Prefer(cards, min, max, CardId.Borger, CardId.Razen, CardId.Caesar);
            if (source == CardId.Stake && hint == HintMsg.SpSummon)
                return Prefer(cards, min, max, CardId.Razen, CardId.Mad, CardId.Pantera, CardId.Sue);
            if (hint == HintMsg.SpSummon && (source == CardId.Sue || source == CardId.Rock || source == CardId.Snow))
                return Prefer(cards, min, max, !Field(CardId.Mad) && !Field(CardId.Start) && source == CardId.Sue ? CardId.Mad : CardId.Razen,
                    CardId.Mad, CardId.Sue, CardId.Caesar, CardId.Borger, CardId.Jiao);
            if (source == CardId.Rock || source == CardId.Continue || ((source == CardId.Caesar || source == CardId.Borger) && hint == HintMsg.ReturnToHand))
                return Prefer(cards, min, max, CardId.Razen, CardId.Mad, CardId.Pantera, CardId.Sue, CardId.Jiao);
            if ((source == CardId.Caesar && hint == HintMsg.Destroy) || (source == CardId.Sue && hint == HintMsg.Control)
                || (source == CardId.Rocks && hint == HintMsg.Destroy) || (source == CardId.Jiao && hint == HintMsg.PosChange)
                || (source == CardId.Mad && (hint == HintMsg.Faceup || hint == HintMsg.ReturnToHand)))
                return Threat(cards, min, max);
            return null;
        }
    }
}
