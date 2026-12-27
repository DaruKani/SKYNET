using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("VanquishSoul", "AI_VanquishSoul")]
    public class VanquishSoulExecutor : RouteExecutor
    {
        private const int Crow = 24508238;
        private const int Razen = 29302858;
        private const int Mad = 29280200;
        private const int Sue = 93156774;
        private const int Jiao = 9091064;
        private const int Borger = 92895501;
        private const int Caesar = 91073013;
        private const int Pantera = 66401502;
        private const int Start = 35550352;
        private const int Stake = 54562327;
        private const int Snow = 60883493;
        private const int Continue = 27345070;
        private const int Rock = 28168628;
        private const int Rocks = 77894049;
        private const int Castel = 82633039;
        private const int Exciton = 46772449;
        private const int Utopia = 84013237;
        private const int Lightning = 56832966;
        private const int Dweller = 21044178;

        private static readonly int[] Starters = { Razen, Mad, Pantera };

        public VanquishSoulExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Crow, CrowEffect);
            AddExecutor(ExecutorType.Activate, Razen, RazenEffect);
            AddExecutor(ExecutorType.Activate, Mad, MadEffect);
            AddExecutor(ExecutorType.Activate, Jiao, JiaoEffect);
            AddExecutor(ExecutorType.Activate, Sue, SueEffect);
            AddExecutor(ExecutorType.Activate, Caesar, CaesarEffect);
            AddExecutor(ExecutorType.Activate, Borger, BorgerEffect);
            AddExecutor(ExecutorType.Activate, Rock, RockEffect);
            AddExecutor(ExecutorType.Activate, Snow, SnowEffect);
            AddExecutor(ExecutorType.Activate, Start, StartEffect);
            AddExecutor(ExecutorType.Activate, Stake, () => !Field(Razen) || !Field(Mad));
            AddExecutor(ExecutorType.Activate, Continue, () => Bot.LifePoints > 500 && !Respond());
            AddExecutor(ExecutorType.Activate, Pantera, () => Card.Location == CardLocation.Hand
                || (Hand(Jiao) && Duel.Player == 0) || Enemy.BattlingMonster != null);
            AddExecutor(ExecutorType.Summon, Mad, () => Field(Jiao) && !Field(Mad) && !Field(Start));
            AddExecutor(ExecutorType.Summon, Razen, () => !Field(Razen));
            AddExecutor(ExecutorType.Summon, Mad, () => !Field(Mad));
            AddExecutor(ExecutorType.Summon, Pantera);
            AddExecutor(ExecutorType.SpSummon, Rock, LinkStarter);
            AddExecutor(ExecutorType.Activate, Rocks, () => Ready() && EnemyBoard());
            AddExecutor(ExecutorType.SpSummon, Rocks, () => Duel.Phase == DuelPhase.Main2 && !Field(Rocks)
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(Rock, Pantera)));
            AddExecutor(ExecutorType.Activate, Castel, DefaultCastelTheSkyblasterMusketeerEffect);
            AddExecutor(ExecutorType.SpSummon, Castel, () => DefaultCastelTheSkyblasterMusketeerSummon() && Pair(4, Mad, Pantera));
            AddExecutor(ExecutorType.SpSummon, Exciton, () => DefaultEvilswarmExcitonKnightSummon() && Pair(4));
            AddExecutor(ExecutorType.Activate, Exciton, DefaultEvilswarmExcitonKnightEffect);
            AddExecutor(ExecutorType.SpSummon, Utopia, () => DefaultNumberS39UtopiaTheLightningSummon() && Pair(4));
            AddExecutor(ExecutorType.SpSummon, Lightning);
            AddExecutor(ExecutorType.Activate, Lightning, DefaultNumberS39UtopiaTheLightningEffect);
            AddExecutor(ExecutorType.SpSummon, Dweller, () => Util.IsTurn1OrMain2() && !Field(Dweller) && Pair(4, Mad, Pantera));
            AddExecutor(ExecutorType.Activate, Dweller, () => Duel.Player == 1 && Duel.LastChainPlayer != 0);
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
            if (Offset(1)) return Hand(Jiao) || DefaultOnBecomeTarget();
            return Offset(2) && Card.Sequence >= 0 && Card.Sequence < 5
                && Enemy.MonsterZone[4 - Card.Sequence] != null;
        }

        private bool MadEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || Offset(0)) return DefaultCheckWhetherBotCanSearch();
            if (Offset(2)) return Enemy.GetFaceupMonsters().Any(c => !c.HasType(CardType.Link)
                && !Bot.GetFaceupMonsters().Any(own => !own.HasType(CardType.Link) && own.Defense < c.Defense));
            return Offset(1) && (Enemy.BattlingMonster != null || Hand(Jiao));
        }

        private bool JiaoEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand) return true;
            if (Offset(2)) return DefaultCheckWhetherBotCanSearch();
            return Offset(1) && Enemy.BattlingMonster != null && Enemy.BattlingMonster.IsAttack();
        }

        private bool SueEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand) return true;
            if (Offset(2)) return !Field(Mad) || !Field(Razen);
            return Offset(1) && Enemy.GetFaceupMonsters().Any() && (Duel.Player == 0 || Respond());
        }

        private bool TagOut()
        {
            return Respond() || (Duel.Player == 0 && Field(Rock)
                && (Field(Pantera) || Field(Mad) || Field(Razen)));
        }

        private bool CaesarEffect()
        {
            if (Card.Location == CardLocation.Hand) return Respond() || TagOut() && EnemyBoard();
            return Ready() && (Offset(1) ? Respond() && DefaultOnBecomeTarget() : Offset(2) && EnemyBoard());
        }

        private bool BorgerEffect()
        {
            if (Card.Location == CardLocation.Hand) return TagOut();
            return Ready() && (Offset(1) ? DefaultCheckWhetherBotCanDraw() && Enemy.LifePoints > 1500
                : Offset(2) && (Enemy.LifePoints <= 1500 || RevealCount(CardAttribute.Dark) == 0));
        }

        private bool RockEffect()
        {
            if (!Ready()) return false;
            if (Hand(Razen) && Grave(Mad) && !Field(Razen) && !Hand(Sue)) return Offset(0);
            if (Offset(1)) return Grave(Razen) || Grave(Mad) || Grave(Sue);
            return Offset(0) && (!Grave(Razen) && !Grave(Mad) || Duel.Player == 1);
        }

        private bool LinkStarter()
        {
            if (Field(Rock)) return false;
            ClientCard starter = Bot.GetFaceupMonsters().Where(c => Starters.Contains(c.Id))
                .OrderByDescending(c => c.Id == Razen).FirstOrDefault();
            if (starter == null || (!Hand(Sue) && !Field(Jiao) && !Hand(Borger)
                && !Util.IsTurn1OrMain2() && !starter.IsDisabled())) return false;
            AI.SelectMaterials(starter);
            return true;
        }

        private bool StartEffect()
        {
            if (Card.Location == CardLocation.Hand) return !Field(Start);
            if (Offset(0) && Field(Jiao) && Field(Mad))
                AI.SelectCard(Jiao); // A FIRE target leaves the DARK Borger eligible.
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
            if (desc == Util.GetStringId(Snow, 2)) return Enemy.GetMonsterCount() > 0;
            return base.OnSelectYesNo(desc);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == Stake && hint == HintMsg.Confirm)
                return Prefer(cards, min, max, _CardId.AshBlossom, Crow, Jiao, Borger, Mad, Razen);
            if (source == Razen && hint == HintMsg.AddToHand)
            {
                if (Field(Start) && Field(Rock) && !Hand(Borger)) return Prefer(cards, min, max, Borger, Jiao, Caesar);
                bool twoFires = RevealCount(CardAttribute.Fire) > 0 && !Field(Jiao) && !Hand(Jiao);
                return Prefer(cards, min, max, twoFires ? Jiao : !Hand(Sue) && !Field(Sue) ? Sue : Borger,
                    Mad, Caesar, Pantera);
            }
            if (source == Jiao && hint == HintMsg.AddToHand && Field(Borger) && !Field(Sue) && !Hand(Sue))
                return Prefer(cards, min, max, Sue, Caesar, Mad);
            if (source == Jiao && hint == HintMsg.AddToHand && Grave(Stake) && !Field(Start) && !Hand(Mad))
                return Prefer(cards, min, max, Mad, Start);
            if ((source == Mad || source == Jiao) && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, !Field(Start) && !Hand(Start) ? Start : source == Mad ? Snow : Borger,
                    Sue, Caesar, Snow, Continue);
            if (source == Start)
            {
                if (hint == HintMsg.Set) return Prefer(cards, min, max, Snow);
                if (hint == HintMsg.Target) return Prefer(cards, min, max, Jiao, Razen, Mad, Sue);
                if (hint == HintMsg.AddToHand)
                {
                    if (Field(Mad) && Field(Jiao) && !Hand(Borger))
                        return Prefer(cards, min, max, Borger, Sue, Caesar);
                    if (Field(Mad) && !Field(Razen) && RevealCount(CardAttribute.Fire) == 0)
                        return Prefer(cards, min, max, Razen, Sue, Jiao);
                    return Prefer(cards, min, max, !Hand(Sue) && !Field(Sue) ? Sue : Caesar, Borger, Razen, Jiao);
                }
            }
            if (source == Sue && hint == HintMsg.SpSummon && Field(Rock) && Field(Mad) && Field(Start))
                return Prefer(cards, min, max, Borger, Razen, Caesar);
            if (source == Stake && hint == HintMsg.SpSummon)
                return Prefer(cards, min, max, Razen, Mad, Pantera, Sue);
            if (hint == HintMsg.SpSummon && (source == Sue || source == Rock || source == Snow))
                return Prefer(cards, min, max, !Field(Mad) && !Field(Start) && source == Sue ? Mad : Razen,
                    Mad, Sue, Caesar, Borger, Jiao);
            if (source == Rock || source == Continue || ((source == Caesar || source == Borger) && hint == HintMsg.ReturnToHand))
                return Prefer(cards, min, max, Razen, Mad, Pantera, Sue, Jiao);
            if ((source == Caesar && hint == HintMsg.Destroy) || (source == Sue && hint == HintMsg.Control)
                || (source == Rocks && hint == HintMsg.Destroy) || (source == Jiao && hint == HintMsg.PosChange)
                || (source == Mad && (hint == HintMsg.Faceup || hint == HintMsg.ReturnToHand)))
                return Threat(cards, min, max);
            return null;
        }
    }
}
