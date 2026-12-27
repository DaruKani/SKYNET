using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Invoked", "AI_Invoked")]
    public class InvokedExecutor : RouteExecutor
    {
        private const int Aleister = 86120751;
        private const int Meltdown = 47679935;
        private const int Invocation = 74063034;
        private const int Reminiscent = 57294268;
        private const int Sword = 37432075;
        private const int Virakam = 10673071;
        private const int Law = 458748;
        private const int Almiraj = 60303245;
        private const int Gardna = 2220237;
        private const int Sorath = 43989315;
        private const int Chorozo = 66532962;
        private const int Baronne = 84815190;
        private const int Omega = 38423248;
        private const int Mechaba = 75286621;
        private const int Baybarron = 70383419;
        private const int Madness = 97973962;
        private const int Aeon = 33166263;
        private const int Augoeides = 97300502;
        private const int Raidjin = 49513164;
        private const int Oceanus = 6772168;
        private const int Masquerena = 65741786;
        private const int LittleKnight = 29301450;

        public InvokedExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Baronne, BaronneEffect);
            AddExecutor(ExecutorType.Activate, Mechaba, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, Raidjin, () => Ready() && Enemy.GetFaceupMonsters().Any(c => !c.HasType(CardType.Link))
                && (Duel.Player == 0 || Respond() || Enemy.BattlingMonster != null));
            AddExecutor(ExecutorType.Activate, Chorozo, () => Enemy.BattlingMonster != null && Duel.Player == 1);
            AddExecutor(ExecutorType.Activate, Augoeides, () => Enemy.GetMonsterCount() > 0 && Ready());
            AddExecutor(ExecutorType.Activate, Aeon, () => EnemyBoard() && (AI.SelectingEffectYn
                || ActivateDescription == Util.GetStringId(Aeon, 0)));
            AddExecutor(ExecutorType.Activate, Meltdown, () => !Field(Meltdown) && (!Hand(Aleister) || !Hand(Reminiscent)));
            AddExecutor(ExecutorType.Activate, Aleister, AleisterEffect);
            AddExecutor(ExecutorType.Summon, Aleister);
            AddExecutor(ExecutorType.SpSummon, Almiraj, () => Hand(Invocation) && UseBody(Aleister));
            AddExecutor(ExecutorType.SpSummon, Gardna, () => Hand(Invocation) && UseBody(Almiraj));
            // Convert both bodies before the set Invocation can banish Baybarron.
            // Sword returns Reminiscent, leaving three graveyard materials for Aeon.
            AddExecutor(ExecutorType.SpSummon, Madness, () => Grave(Sword) && Field(Virakam)
                && UseBody(Reminiscent, Baybarron));
            AddExecutor(ExecutorType.Activate, Sword, () => Card.Location == CardLocation.Grave && Grave(Reminiscent)
                && Field(Virakam) && Bot.HasInMonstersZone(Madness));
            AddExecutor(ExecutorType.Activate, Reminiscent, () => Card.Location == CardLocation.Hand
                && Field(Virakam) && Field(Baronne) && !Field(Aeon));
            AddExecutor(ExecutorType.Activate, Invocation, () => Card.Location == CardLocation.Grave
                || !Field(Aleister) || !Hand(Sword));
            AddExecutor(ExecutorType.Activate, Sorath, SorathEffect);
            AddExecutor(ExecutorType.SpSummon, Chorozo, () => Field(Sorath) && UseBody(Gardna, Aleister));
            AddExecutor(ExecutorType.SpSummon, Baronne, () => Synchro(10, Chorozo, Sorath));
            AddExecutor(ExecutorType.Activate, Omega, () => Card.Location != CardLocation.MonsterZone || Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Activate, Reminiscent, () => Card.Location == CardLocation.Hand
                ? !Field(Gardna) && !Field(Sorath) : Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Summon, Reminiscent);
            AddExecutor(ExecutorType.Activate, Virakam, Ready);
            AddExecutor(ExecutorType.Activate, Baybarron, () => Card.Location != CardLocation.Grave || Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Activate, Sword);
            AddExecutor(ExecutorType.Activate, Madness, () => Bot.Hand.Count >= 2 && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Law, () => DefaultOnBecomeTarget()
                || Duel.Player == 0 && Duel.Phase == DuelPhase.BattleStep && Bot.GetFaceupMonsters().Any(c => c.Attacked));
            // On the shorter opening Virakam is the only protection for Aeon.
            AddExecutor(ExecutorType.SpSummon, Masquerena, () => Field(Aeon) && Field(Baronne)
                && UseBody(Reminiscent, Virakam));
            AddExecutor(ExecutorType.Activate, Masquerena, () => Respond() && EnemyBoard()
                && Bot.HasInExtra(LittleKnight) && Bot.GetFaceupMonsters().Count(c => c.HasType(CardType.Effect)) > 1);
            AddExecutor(ExecutorType.Activate, LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, Oceanus, OceanusEffect);
            AddExecutor(ExecutorType.SpellSet, Law);
            FinishRoutes();
        }

        private bool OceanusEffect()
        {
            if (Card.Location != CardLocation.Grave || Duel.Player != 0 || Duel.Turn <= 1 || Duel.Phase != DuelPhase.Main1)
                return false;
            ClientCard attacker = Bot.GetFaceupMonsters().Where(c => c.HasType(CardType.Fusion) && !c.Attacked)
                .OrderByDescending(c => c.Attack).FirstOrDefault();
            if (attacker == null || !Enemy.GetMonsters().Any()) return false;
            AI.SelectCard(attacker);
            return true;
        }

        private bool LittleKnightEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(LittleKnight, 0))
            {
                ClientCard target = Util.GetBestEnemyCard();
                if (target == null || Duel.Player == 0 && Enemy.GetMonsterCount() == 0) return false;
                AI.SelectCard(target);
                return true;
            }

            ClientCard enemy = Enemy.GetFaceupMonsters().OrderByDescending(c => c.Attack).FirstOrDefault();
            if (enemy == null || !Respond()) return false;
            AI.SelectCard(Card);
            AI.SelectNextCard(enemy);
            return true;
        }

        private bool UseBody(params int[] ids)
        {
            List<ClientCard> bodies = Bot.GetFaceupMonsters().Where(c => ids.Contains(c.Id)).ToList();
            if (!ids.All(id => bodies.Any(c => c.Id == id))) return false;
            AI.SelectMaterials(ids.Select(id => bodies.First(c => c.Id == id)).ToList());
            return true;
        }

        private bool AleisterEffect()
        {
            if (Card.Location != CardLocation.Hand)
                return Ready() && DefaultCheckWhetherBotCanSearch();
            if (Field(Sorath) && Field(Gardna) && !Grave(Aleister))
            {
                AI.SelectCard(Sorath);
                return true;
            }
            if (Bot.BattlingMonster == null || !Bot.BattlingMonster.HasType(CardType.Fusion)) return false;
            AI.SelectCard(Bot.BattlingMonster);
            return true;
        }

        private bool SorathEffect()
        {
            if (Card.Location == CardLocation.Grave) return true;
            if (!Ready() || !Grave(Aleister) && Duel.Player == 0) return false;
            AI.SelectCard(Aleister, Reminiscent, Virakam);
            return true;
        }

        private bool BaronneEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(Baronne, 1)) return Respond();
            if (ActivateDescription != Util.GetStringId(Baronne, 0)) return false;
            if (Field(Omega) && Bot.HasInDeck(Reminiscent))
            {
                AI.SelectCard(Omega);
                return true;
            }
            ClientCard target = Util.GetBestEnemyCard();
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Aeon, 2)) return false;
            if (desc == Util.GetStringId(Baybarron, 2)) return Enemy.Graveyard.Any(c => c.IsMonster());
            return base.OnSelectYesNo(desc);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == Invocation || source == Sword || source == Sorath)
            {
                if (hint == HintMsg.SpSummon)
                {
                    if (source == Sorath) return Prefer(cards, min, max, Omega, Mechaba, Aleister, Reminiscent);
                    if (source == Sword) return Prefer(cards, min, max, Baybarron, Mechaba, Sorath, Augoeides);
                    return Prefer(cards, min, max, Field(Gardna) && !Field(Sorath) ? Sorath : Aeon,
                        Mechaba, Oceanus, Baybarron, Augoeides, Sorath, Raidjin);
                }
                if (hint == HintMsg.FusionMaterial)
                    return Prefer(cards, min, max, Almiraj, Aleister, Sorath, Mechaba, Chorozo, Baybarron, Reminiscent);
                if (hint == HintMsg.ReturnToHand) return Prefer(cards, min, max, Reminiscent, Aleister, Invocation);
            }
            if (source == Reminiscent && hint == HintMsg.Remove) return Prefer(cards, min, max, Mechaba, Raidjin);
            if (source == Masquerena && hint == HintMsg.SpSummon) return Prefer(cards, min, max, LittleKnight);
            if (source == Masquerena && hint == HintMsg.LinkMaterial)
                return Prefer(cards, min, max, Masquerena, Madness, Reminiscent, Virakam, Aeon, Baronne);
            if (source == Madness && cards.Any(c => c.IsCode(Law) && c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, Law, Invocation);
            if (source == Reminiscent || source == Virakam || source == Madness)
                return Prefer(cards, min, max, source == Reminiscent || Hand(Invocation) ? Sword : Invocation, Invocation, Law);
            if (source == Omega && hint == HintMsg.SpSummon) return Prefer(cards, min, max, Reminiscent, Aleister);
            if (source == Law && hint == HintMsg.SpSummon) return Prefer(cards, min, max, Mechaba, Augoeides, Sorath);
            if (hint == HintMsg.Remove || hint == HintMsg.Destroy || source == Raidjin)
                return Threat(cards, min, max);
            return null;
        }
    }
}
