using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("SacredBeastFiendsmith", "AI_SacredBeastFiendsmith")]
    public class SacredBeastFiendsmithExecutor : FiendsmithRouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int Raviel = 96345184; // Infinity of the Sacred Beasts - Raviel, Lord of Phantasms
            public const int Summoner = 22734799; // Summoner of the Sacred Beasts
            public const int Martyr = 59138498; // Martyr of the Sacred Beasts
            public const int Hamon = 50251045; // Calamity of the Sacred Beasts - Hamon, Lord of Striking Thunder
            public const int Uria = 23856331; // Inferno of the Sacred Beasts - Uria, Lord of Searing Flames
            public const int FiendsmithEngraver = 60764609; // Fiendsmith Engraver
            public const int LacrimaTheCrimsonTears = 28803166; // Lacrima the Crimson Tears

            // Spell Cards
            public const int Released = 38776201; // Sacred Beasts Released
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Thunderclap = 1259915; // Sacred Beasts Thunderclap
            public const int Paradise = 65861210; // Fallen Paradise of the Sacred Beasts
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Raigeki = 12580477; // Raigeki

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence
            public const int Assault = 50147815; // Sacred Beasts Combined Assault

            // Extra Deck
            public const int Varudras = 70636044; // Varudras, the Final Bringer of the End Times
            public const int Chaos = 7894706; // The Chaotic Phantasmal Sacred Beasts (Overframe 7894707)
            public const int Colossus = 15291624; // Thunder Dragon Colossus
            public const int Gustav = 56910167; // Superdreadnought Rail Cannon Gustav Max
            public const int MoonOfTheClosedHeaven = 71818935; // Moon of the Closed Heaven
            public const int Reprodocus = 34989413; // Reprodocus
            public const int FiendsmithsRequiem = 2463794; // Fiendsmith's Requiem
            public const int Quartet = 27519978; // Charmer Quartet in Bloom
            public const int FiendsmithsSequence = 49867899; // Fiendsmith's Sequence
            public const int Chorozo = 66532962; // Magistus Chorozo
            public const int FiendsmithsLacrima = 46640168; // Fiendsmith's Lacrima
            public const int Baronne = 84815190; // Baronne de Fleur
            public const int DDDWaveHighKingCaesar = 79559912; // D/D/D Wave High King Caesar
        }

        private static readonly int[] Beasts = { CardId.Raviel, CardId.Hamon, CardId.Uria };

        public SacredBeastFiendsmithExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Varudras, VarudrasEffect);
            AddExecutor(ExecutorType.Activate, CardId.Chaos, () => Ready() && Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled())
                && (Duel.Player == 0 || Respond() || Enemy.BattlingMonster != null));
            AddExecutor(ExecutorType.Activate, CardId.Colossus);
            AddExecutor(ExecutorType.Activate, CardId.Gustav);
            AddExecutor(ExecutorType.Activate, CardId.Released, DefaultCheckWhetherBotCanSearch);
            AddExecutor(ExecutorType.Activate, CardId.Hamon, () => Card.Location != CardLocation.Hand
                || !Hand(CardId.Released) && !Grave(CardId.Released) && Searchable(CardId.Released));
            AddExecutor(ExecutorType.Activate, CardId.Raviel, () => Card.Location == CardLocation.Hand
                ? DefaultCheckWhetherBotCanSearch() && (!Hand(CardId.Uria) || !Hand(CardId.Summoner))
                : Ready() && Enemy.GetMonsterCount() >= 2 && Bot.GetFaceupMonsters().Count(c => c.Id == CardId.Martyr) >= 2);
            AddExecutor(ExecutorType.Activate, CardId.Summoner, SummonerEffect);
            AddExecutor(ExecutorType.Summon, CardId.Martyr);
            AddExecutor(ExecutorType.Activate, CardId.Martyr, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Thunderclap, () => Card.Location != CardLocation.Hand || !Field(CardId.Thunderclap));
            AddExecutor(ExecutorType.Activate, CardId.Uria, UriaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Paradise, ParadiseEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Chaos, () => Enemy.GetMonsterCount() >= 2 || Util.IsTurn1OrMain2());
            AddExecutor(ExecutorType.SpSummon, CardId.Gustav, () => Enemy.LifePoints <= 2000 && Pair(10, CardId.Uria, CardId.Hamon, CardId.Raviel));
            AddExecutor(ExecutorType.SpSummon, CardId.Varudras, () => !Field(CardId.Varudras)
                && (Util.IsTurn1OrMain2() || Field(CardId.Uria)) && Pair(10, CardId.Uria, CardId.Hamon, CardId.Raviel));
            AddExecutor(ExecutorType.SpSummon, CardId.Reprodocus, LinkMartyrs);
            AddExecutor(ExecutorType.Activate, CardId.Reprodocus, LightConversion);
            AddExecutor(ExecutorType.SpSummon, Requiem, () => Field(CardId.Reprodocus) && Live(Crimson)
                && Bot.GetFaceupMonsters().Any(c => c.Id == CardId.Martyr && c.HasAttribute(CardAttribute.Light))
                && Spend(CardId.Martyr));
            AddExecutor(ExecutorType.SpSummon, CardId.Quartet, () => Field(Lacrima) && Field(Engraver)
                && Grave(CardId.Summoner) && Spend(CardId.Reprodocus, Sequence));
            AddExecutor(ExecutorType.Activate, CardId.Quartet, RevivePair);
            AddExecutor(ExecutorType.SpSummon, CardId.Chorozo, () => Spend(CardId.Quartet, Sequence));
            AddExecutor(ExecutorType.Activate, CardId.Chorozo, () => Duel.Player == 1 && Enemy.BattlingMonster != null);
            AddExecutor(ExecutorType.SpSummon, CardId.Baronne, () => Spend(CardId.Chorozo, Engraver));
            AddExecutor(ExecutorType.Activate, CardId.Baronne, BaronneEffect);
            // With only two Martyrs, Moon can still start the Fiendsmith line.
            AddExecutor(ExecutorType.SpSummon, Moon, () => !Field(Moon) && !Field(Caesar)
                && Live(Crimson) && Spend(CardId.Martyr, CardId.Martyr));
            AddFiendsmithRoutes(CardId.Martyr, CardId.Summoner);
            AddExecutor(ExecutorType.SpSummon, CardId.Colossus, () => Field(CardId.Summoner) && Spend(CardId.Summoner));
            AddExecutor(ExecutorType.Activate, CardId.Assault, () => Card.Location == CardLocation.Grave
                || Enemy.GetFaceupMonsters().Any() && (Duel.Player == 0 || Respond() || Duel.Phase >= DuelPhase.BattleStart));
            FinishRoutes();
        }

        private bool LinkMartyrs()
        {
            if (Field(CardId.Reprodocus) || !Live(Crimson) || !Field(CardId.Summoner)) return false;
            var martyrs = Bot.GetFaceupMonsters().Where(c => c.Id == CardId.Martyr).ToList();
            if (martyrs.Count != 3) return false;
            // Keep the Fiend directly under the Extra Monster Zone we will use.
            ClientCard keep = martyrs.FirstOrDefault(c => c.Sequence == 1 && Enemy.MonsterZone[6] == null
                || c.Sequence == 3 && Enemy.MonsterZone[5] == null);
            if (keep == null) return false;
            AI.SelectMaterials(martyrs.Where(c => c != keep).ToList());
            return true;
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                if (cardId == CardId.Martyr) return available & (Zones.z1 | Zones.z3);
                if (cardId == CardId.Reprodocus)
                {
                    if (Bot.MonsterZone[1] != null && Bot.MonsterZone[1].Id == CardId.Martyr) return Zones.z5 & available;
                    if (Bot.MonsterZone[3] != null && Bot.MonsterZone[3].Id == CardId.Martyr) return Zones.z6 & available;
                }
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        private bool LightConversion()
        {
            if (!Ready() || ActivateDescription != Util.GetStringId(CardId.Reprodocus, 1)) return false;
            int linked = Card.Sequence == 5 ? 1 : Card.Sequence == 6 ? 3 : -1;
            if (linked < 0 || Bot.MonsterZone[linked] == null || Bot.MonsterZone[linked].Id != CardId.Martyr) return false;
            AI.SelectAttribute(CardAttribute.Light);
            return true;
        }

        private bool RevivePair()
        {
            if (!Ready() || !Grave(Sequence) || !Grave(CardId.Summoner)) return false;
            AI.SelectCard(Sequence, CardId.Summoner);
            return true;
        }

        private bool VarudrasEffect()
        {
            // The delayed destruction trigger can also open a new chain on the opposing turn.
            if (ActivateDescription == Util.GetStringId(CardId.Varudras, 2)) return EnemyBoard();
            return Ready() && (Respond() || Duel.Player == 0 && EnemyBoard());
        }

        private bool BaronneEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Baronne, 1)) return Respond();
            if (ActivateDescription != Util.GetStringId(CardId.Baronne, 0)) return false;
            ClientCard target = Util.GetBestEnemyCard();
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool SummonerEffect()
        {
            if (Card.Location == CardLocation.Hand) return Beasts.Any(Hand) || Hand(CardId.Martyr) && !Field(CardId.Martyr);
            if (Card.Location == CardLocation.Grave) return Beasts.Any(Grave) || !Field(CardId.Martyr) && Grave(CardId.Martyr);
            // The fourth main zone must stay free until Quartet revives both targets.
            if (!Ready() || !Beasts.Any(Hand) && !Beasts.Any(Grave)) return false;
            if (Hand(CardId.Uria) && !Hand(CardId.Assault) && Field(Caesar) && Searchable(CardId.Assault)) return false;
            if (!Field(Caesar) && (Field(Lacrima) || Field(CardId.Baronne) || Field(CardId.Reprodocus) || Field(Sequence) || Field(CardId.Quartet) || Field(CardId.Chorozo)
                || Field(Moon) || Bot.GetFaceupMonsters().Count(c => c.Id == CardId.Martyr) >= 2)) return false;
            ClientCard cost = Bot.Hand.Where(c => c.Id != CardId.Assault).OrderBy(DiscardRank).FirstOrDefault();
            if (cost == null) return false;
            AI.SelectCard(cost);
            return true;
        }

        private bool UriaEffect()
        {
            if (Card.Location == CardLocation.Hand)
                return Searchable(CardId.Assault) && (Grave(CardId.Summoner) && !Field(CardId.Reprodocus) && !Field(CardId.Quartet)
                    || Field(CardId.Summoner) && Field(Caesar)
                    || Hand(CardId.Summoner) && !Hand(CardId.Raviel));
            ClientCard target = Util.GetBestEnemySpell();
            if (target == null || !Ready()) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool ParadiseEffect()
        {
            if (Card.Location == CardLocation.Hand || !Card.IsFaceup()) return !Field(CardId.Paradise);
            if (ActivateDescription == Util.GetStringId(CardId.Paradise, 1)) return DefaultCheckWhetherBotCanDraw();
            // The second Paradise conversion trades the returned Link bodies for
            // Raviel when the trap is already covered or the Synchro line is unavailable.
            if (Field(CardId.Quartet) && Field(Sequence) && Field(Engraver) && Field(Lacrima)
                && Bot.HasInDeck(CardId.Raviel) && (Hand(CardId.Assault) && Hand(CardId.Uria) || !Bot.HasInExtra(CardId.Chorozo) || !Bot.HasInExtra(CardId.Baronne)))
                return true;
            return Bot.GetMonsterCount() < 5 && Bot.GetSpells().Count(c => c.IsFaceup() && c.Id == CardId.Thunderclap) == 3;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc != Util.GetStringId(CardId.Varudras, 3)) return base.OnSelectYesNo(desc);
            // A negated Spell/Trap activation can still occupy a client zone even
            // though the server no longer offers it for the mandatory destruction.
            int previous = Duel.SolvingChainIndex - 2;
            ChainInfo link = previous >= 0 && previous < Duel.CurrentChainInfo.Count
                ? Duel.CurrentChainInfo[previous] : null;
            if (Enemy.GetMonsterCount() > 0) return true;
            return Enemy.GetSpells().Any(c => link == null || c != link.RelatedCard);
        }

        private static int DiscardRank(ClientCard card)
        {
            if (card.IsCode(CardId.Thunderclap, Engraver, CardId.Released)) return 0;
            if (card.IsCode(CardId.Martyr, CardId.Summoner, CardId.Raviel, CardId.Uria)) return 3;
            if (card.IsCode(CardId.Paradise, CardId.Hamon, CardId.Assault)) return 2;
            return 1;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.Released && hint == HintMsg.AddToHand && cards.Any(c => c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, Hand(CardId.Raviel) ? CardId.Uria : CardId.Raviel, Hand(CardId.Summoner) ? CardId.Hamon : CardId.Summoner, CardId.Martyr, CardId.Uria, CardId.Hamon);
            if (source == CardId.Raviel && hint == HintMsg.AddToHand && cards.Any(c => c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, !Hand(CardId.Released) && !Grave(CardId.Released) && !Hand(CardId.Hamon) ? CardId.Hamon
                    : !Hand(CardId.Summoner) ? CardId.Summoner : !Hand(CardId.Martyr) ? CardId.Martyr : CardId.Uria, CardId.Hamon);
            if (source == CardId.Hamon && hint == HintMsg.AddToHand && cards.Any(c => c.Location == CardLocation.Deck)) return Prefer(cards, min, max, CardId.Released, CardId.Paradise);
            if (source == CardId.Martyr && hint == HintMsg.ToField)
                return Prefer(cards, min, max, Field(CardId.Thunderclap) ? CardId.Paradise : CardId.Thunderclap, CardId.Paradise);
            if (source == CardId.Paradise)
            {
                if (hint == HintMsg.ToGrave) return Prefer(cards, min, max, CardId.Thunderclap, CardId.Quartet, Engraver, Sequence);
                if (hint == HintMsg.SpSummon && Field(CardId.Summoner) && Field(Lacrima)) return Prefer(cards, min, max, CardId.Raviel);
                if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, !Field(CardId.Martyr) ? CardId.Martyr : CardId.Summoner, CardId.Hamon, CardId.Raviel);
            }
            if ((source == CardId.Summoner || source == CardId.Assault) && hint == HintMsg.SpSummon)
                return Prefer(cards, min, max, Field(Caesar) && Grave(CardId.Uria) ? CardId.Uria : CardId.Raviel, CardId.Hamon, CardId.Uria, CardId.Martyr, CardId.Chaos);
            if ((source == CardId.Released || source == CardId.Uria || source == CardId.Summoner || source == CardId.Raviel || source == CardId.Hamon)
                && cards.Count > 0 && cards.All(c => c.Location == CardLocation.Hand) && hint != HintMsg.SpSummon)
            {
                if (source == CardId.Summoner) return Prefer(cards, min, max, CardId.Summoner);
                if (source == CardId.Uria) return Prefer(cards, min, max, CardId.Uria);
                if (source == CardId.Hamon) return Prefer(cards, min, max, CardId.Hamon);
                if (max > 0 && min <= max && min <= cards.Count)
                    return cards.OrderBy(DiscardRank).Take(min > 0 ? min : 1).ToList();
            }
            // After the second detach the script offers both fields without a destroy hint.
            if (source == CardId.Varudras && min == 1 && max == 1 && cards.All(c => c.IsOnField()))
                return Threat(cards, min, max);
            if (hint == HintMsg.Disable || hint == HintMsg.Destroy) return Threat(cards, min, max);
            return base.SelectRoute(source, cards, min, max, hint, cancelable);
        }
    }
}
