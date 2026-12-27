using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Invoked", "AI_Invoked")]
    public class InvokedExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Aleister = 86120751; // Aleister the Invoker
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int Reminiscent = 57294268; // Aleister the Reminiscent
            public const int Virakam = 10673071; // Virakam, the Divine Spirit of Artifice
            public const int MaxxC = 23434538; // Maxx "C"
            public const int GhostBelleHauntedMansion = 73642296; // Ghost Belle & Haunted Mansion

            // Spell Cards
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Meltdown = 47679935; // Magical Meltdown
            public const int Invocation = 74063034; // Invocation
            public const int Sword = 37432075; // Invocation - "Sword"
            public const int Law = 458748; // The Book of the Law
            public const int Terraforming = 73628505; // Terraforming
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Raigeki = 12580477; // Raigeki

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence
            public const int SolemnJudgment = 41420027; // Solemn Judgment

            // Extra Deck
            public const int Almiraj = 60303245; // Salamangreat Almiraj
            public const int Gardna = 2220237; // Secure Gardna
            public const int Sorath = 43989315; // Invoked Sorath
            public const int Masquerena = 65741786; // I:P Masquerena
            public const int Chorozo = 66532962; // Magistus Chorozo
            public const int Baronne = 84815190; // Baronne de Fleur
            public const int Omega = 38423248; // Invoked Magistus Omega
            public const int Mechaba = 75286621; // Invoked Mechaba
            public const int LittleKnight = 29301450; // S:P Little Knight
            public const int Baybarron = 70383419; // Invoked Baybarron
            public const int Madness = 97973962; // Aleister the Invoker of Madness
            public const int Aeon = 33166263; // Hyperinvoked Aeon
            public const int Augoeides = 97300502; // Invoked Augoeides
            public const int Raidjin = 49513164; // Invoked Raidjin
            public const int Oceanus = 6772168; // Invoked Oceanus
        }

        public InvokedExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Baronne, BaronneEffect);
            AddExecutor(ExecutorType.Activate, CardId.Mechaba, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, CardId.Raidjin, () => Ready() && Enemy.GetFaceupMonsters().Any(c => !c.HasType(CardType.Link))
                && (Duel.Player == 0 || Respond() || Enemy.BattlingMonster != null));
            AddExecutor(ExecutorType.Activate, CardId.Chorozo, () => Enemy.BattlingMonster != null && Duel.Player == 1);
            AddExecutor(ExecutorType.Activate, CardId.Augoeides, () => Enemy.GetMonsterCount() > 0 && Ready());
            AddExecutor(ExecutorType.Activate, CardId.Aeon, () => EnemyBoard() && (AI.SelectingEffectYn
                || ActivateDescription == Util.GetStringId(CardId.Aeon, 0)));
            AddExecutor(ExecutorType.Activate, CardId.Meltdown, () => !Field(CardId.Meltdown) && (!Hand(CardId.Aleister) || !Hand(CardId.Reminiscent)));
            AddExecutor(ExecutorType.Activate, CardId.Aleister, AleisterEffect);
            AddExecutor(ExecutorType.Summon, CardId.Aleister);
            AddExecutor(ExecutorType.SpSummon, CardId.Almiraj, () => Hand(CardId.Invocation) && UseBody(CardId.Aleister));
            AddExecutor(ExecutorType.SpSummon, CardId.Gardna, () => Hand(CardId.Invocation) && UseBody(CardId.Almiraj));
            // Use Sorath from the graveyard when Law is available or searchable.
            // Save Invocation to put Oceanus in the vacated Extra Monster Zone.
            AddExecutor(ExecutorType.SpSummon, CardId.Chorozo, () => ShortOceanus()
                && Field(CardId.Virakam) && UseBody(CardId.Reminiscent, CardId.Baybarron));
            AddExecutor(ExecutorType.SpSummon, CardId.Madness, () => ShortOceanus()
                && UseBody(CardId.Chorozo, CardId.Virakam));
            AddExecutor(ExecutorType.Activate, CardId.Sorath, () => ShortOceanus()
                && Card.Location == CardLocation.Grave && Field(CardId.Madness));
            AddExecutor(ExecutorType.Activate, CardId.Law, () => ShortOceanus()
                && Field(CardId.Aeon) && Field(CardId.Madness) && Duel.Player == 0);
            AddExecutor(ExecutorType.Activate, CardId.Sword, () => ShortOceanus() && Card.Location == CardLocation.Grave
                && Grave(CardId.Reminiscent) && Field(CardId.Virakam));
            AddExecutor(ExecutorType.Activate, CardId.Reminiscent, () => ShortOceanus()
                && Card.Location == CardLocation.Hand && Field(CardId.Baybarron) && Field(CardId.Virakam));
            // Convert both bodies before the set Invocation can banish Baybarron.
            // Sword returns Reminiscent, leaving three graveyard materials for Aeon.
            AddExecutor(ExecutorType.SpSummon, CardId.Madness, () => Grave(CardId.Sword) && Field(CardId.Virakam)
                && UseBody(CardId.Reminiscent, CardId.Baybarron));
            AddExecutor(ExecutorType.Activate, CardId.Sword, () => Card.Location == CardLocation.Grave && Grave(CardId.Reminiscent)
                && Field(CardId.Virakam) && Bot.HasInMonstersZone(CardId.Madness) && !OceanusPlan());
            AddExecutor(ExecutorType.Activate, CardId.Reminiscent, () => Card.Location == CardLocation.Hand
                && Field(CardId.Virakam) && Field(CardId.Baronne) && !Field(CardId.Aeon));
            AddExecutor(ExecutorType.Activate, CardId.Invocation, () => Card.Location == CardLocation.Grave
                || !Field(CardId.Aleister) || !Hand(CardId.Sword));
            AddExecutor(ExecutorType.Activate, CardId.Sorath, SorathEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Chorozo, () => Field(CardId.Sorath) && UseBody(CardId.Gardna, CardId.Aleister));
            AddExecutor(ExecutorType.SpSummon, CardId.Baronne, () => Synchro(10, CardId.Chorozo, CardId.Sorath));
            AddExecutor(ExecutorType.Activate, CardId.Omega, () => Card.Location != CardLocation.MonsterZone || Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Reminiscent, () => Card.Location == CardLocation.Hand
                ? !Field(CardId.Gardna) && !Field(CardId.Sorath) : Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Summon, CardId.Reminiscent);
            AddExecutor(ExecutorType.Activate, CardId.Virakam, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Baybarron, () => Card.Location != CardLocation.Grave || Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Sword, () => Card.Location != CardLocation.Grave
                || !OceanusPlan() || !Field(CardId.Baronne));
            AddExecutor(ExecutorType.Activate, CardId.Madness, () => (!ShortOceanus() || !Hand(CardId.Law)) && !Field(CardId.Mechaba)
                && Bot.Hand.Count >= 2 && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Law, () => DefaultOnBecomeTarget()
                || Duel.Player == 0 && Duel.Phase == DuelPhase.BattleStep && Bot.GetFaceupMonsters().Any(c => c.Attacked));
            // On the shorter opening Virakam is the only protection for Aeon.
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, () => Field(CardId.Aeon) && Field(CardId.Baronne)
                && UseBody(CardId.Reminiscent, CardId.Virakam));
            AddExecutor(ExecutorType.Activate, CardId.Masquerena, () => Respond() && EnemyBoard()
                && Bot.HasInExtra(CardId.LittleKnight) && Bot.GetFaceupMonsters().Count(c => c.HasType(CardType.Effect)) > 1);
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, CardId.Oceanus, OceanusEffect);
            AddExecutor(ExecutorType.SpellSet, CardId.Law);
            FinishRoutes();
        }

        private bool OceanusPlan()
        {
            // Madness spends a discard to find the missing Spell. Preserve the
            // cheaper opening unless we have Law or a spare copy to discard.
            return Bot.HasInExtra(CardId.Mechaba) && Bot.HasInExtra(CardId.Oceanus)
                && (Hand(CardId.Law) || Field(CardId.Madness) && Field(CardId.Aeon)
                    || Bot.Hand.GroupBy(c => c.Id).Any(group => group.Count() > 1));
        }

        private bool ShortOceanus()
        {
            return OceanusPlan() && !Field(CardId.Baronne)
                && (Grave(CardId.Sorath) || Field(CardId.Madness));
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (cardId == CardId.Oceanus && player == 0 && location == CardLocation.MonsterZone)
                return available & 0x60;
            return base.OnSelectPlace(cardId, player, location, available);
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
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.LittleKnight, 0))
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
            if (Field(CardId.Sorath) && Field(CardId.Gardna) && !Grave(CardId.Aleister))
            {
                AI.SelectCard(CardId.Sorath);
                return true;
            }
            if (Bot.BattlingMonster == null || !Bot.BattlingMonster.HasType(CardType.Fusion)) return false;
            AI.SelectCard(Bot.BattlingMonster);
            return true;
        }

        private bool SorathEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return !ShortOceanus() || Field(CardId.Madness);
            if (!Ready() || !Grave(CardId.Aleister) && Duel.Player == 0) return false;
            AI.SelectCard(CardId.Aleister, CardId.Reminiscent, CardId.Virakam);
            return true;
        }

        private bool BaronneEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Baronne, 1)) return Respond();
            if (ActivateDescription != Util.GetStringId(CardId.Baronne, 0)) return false;
            if (Field(CardId.Omega) && Bot.HasInDeck(CardId.Reminiscent))
            {
                AI.SelectCard(CardId.Omega);
                return true;
            }
            ClientCard target = Util.GetBestEnemyCard();
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Aeon, 2)) return false;
            if (desc == Util.GetStringId(CardId.Baybarron, 2)) return Enemy.Graveyard.Any(c => c.IsMonster());
            return base.OnSelectYesNo(desc);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            // The long line already banished Sorath to make Omega. Sword
            // recycles that LIGHT material, so keep Mechaba in the Extra Deck.
            if (source == CardId.Reminiscent && hint == HintMsg.Remove && OceanusPlan())
                return Prefer(cards, min, max, Field(CardId.Baronne) ? CardId.Raidjin : CardId.Sorath);
            if (source == CardId.Sorath && hint == HintMsg.SpSummon && ShortOceanus())
                return Prefer(cards, min, max, CardId.Aeon);
            if (source == CardId.Sword && hint == HintMsg.ReturnToHand && Field(CardId.Mechaba) && Field(CardId.Madness))
                return Prefer(cards, min, max, CardId.Invocation);
            if (source == CardId.Invocation && Field(CardId.Mechaba) && Field(CardId.Madness))
            {
                if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Oceanus);
                if (hint == HintMsg.FusionMaterial) return Prefer(cards, min, max,
                    CardId.Madness, CardId.Reminiscent, CardId.Omega, CardId.Aleister);
            }
            if (source == CardId.Invocation && OceanusPlan() && Field(CardId.Madness) && Field(CardId.Aeon))
            {
                if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Mechaba);
                if (hint == HintMsg.FusionMaterial)
                    return Prefer(cards, min, max, CardId.Aleister, CardId.Gardna, CardId.Reminiscent, CardId.Sorath);
            }
            if (source == CardId.Madness && OceanusPlan())
            {
                if (cards.Any(c => c.Location == CardLocation.Deck))
                    return Prefer(cards, min, max, ShortOceanus() ? CardId.Law : CardId.Invocation);
                if (min == 1 && max == 1)
                {
                    ClientCard spare = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand)
                        .OrderByDescending(c => Bot.Hand.Count(other => other.Id == c.Id))
                        .ThenBy(c => c.IsCode(CardId.Law, CardId.Invocation)).FirstOrDefault();
                    if (spare != null) return new List<ClientCard> { spare };
                }
            }
            if (source == CardId.Invocation || source == CardId.Sword || source == CardId.Sorath)
            {
                if (hint == HintMsg.SpSummon)
                {
                    if (source == CardId.Sorath) return Prefer(cards, min, max, CardId.Omega, CardId.Mechaba, CardId.Aleister, CardId.Reminiscent);
                    if (source == CardId.Sword) return Prefer(cards, min, max, CardId.Baybarron, CardId.Mechaba, CardId.Sorath, CardId.Augoeides);
                    return Prefer(cards, min, max, Field(CardId.Gardna) && !Field(CardId.Sorath) ? CardId.Sorath : CardId.Aeon,
                        CardId.Mechaba, CardId.Oceanus, CardId.Baybarron, CardId.Augoeides, CardId.Sorath, CardId.Raidjin);
                }
                if (hint == HintMsg.FusionMaterial)
                    return Prefer(cards, min, max, CardId.Almiraj, CardId.Aleister, CardId.Sorath, CardId.Mechaba, CardId.Chorozo, CardId.Baybarron, CardId.Reminiscent);
                if (hint == HintMsg.ReturnToHand) return Prefer(cards, min, max, CardId.Reminiscent, CardId.Aleister, CardId.Invocation);
            }
            if (source == CardId.Reminiscent && hint == HintMsg.Remove) return Prefer(cards, min, max, CardId.Mechaba, CardId.Raidjin);
            if (source == CardId.Masquerena && hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.LittleKnight);
            if (source == CardId.Masquerena && hint == HintMsg.LinkMaterial)
                return Prefer(cards, min, max, CardId.Masquerena, CardId.Madness, CardId.Reminiscent, CardId.Virakam, CardId.Aeon, CardId.Baronne);
            if (source == CardId.Madness && cards.Any(c => c.IsCode(CardId.Law) && c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, CardId.Law, CardId.Invocation);
            if (source == CardId.Reminiscent || source == CardId.Virakam || source == CardId.Madness)
                return Prefer(cards, min, max, source == CardId.Reminiscent || Hand(CardId.Invocation) ? CardId.Sword : CardId.Invocation, CardId.Invocation, CardId.Law);
            if (source == CardId.Omega && hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Reminiscent, CardId.Aleister);
            if (source == CardId.Law && hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Mechaba, CardId.Augoeides, CardId.Sorath);
            if (hint == HintMsg.Remove || hint == HintMsg.Destroy || source == CardId.Raidjin)
                return Threat(cards, min, max);
            return null;
        }
    }
}
