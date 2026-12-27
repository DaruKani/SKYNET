using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("SacredBeastFiendsmith", "AI_SacredBeastFiendsmith")]
    public class SacredBeastFiendsmithExecutor : FiendsmithRouteExecutor
    {
        private const int Released = 38776201;
        private const int Raviel = 96345184;
        private const int Summoner = 22734799;
        private const int Martyr = 59138498;
        private const int Hamon = 50251045;
        private const int Uria = 23856331;
        private const int Thunderclap = 1259915;
        private const int Paradise = 65861210;
        private const int Assault = 50147815;
        private const int Varudras = 70636044;
        private const int Chaos = 7894706;
        private const int Colossus = 15291624;
        private const int Gustav = 56910167;
        private const int Reprodocus = 34989413;
        private const int Quartet = 27519978;
        private const int Chorozo = 66532962;
        private const int Baronne = 84815190;

        private static readonly int[] Beasts = { Raviel, Hamon, Uria };

        public SacredBeastFiendsmithExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Varudras, () => Respond() || EnemyBoard() && Duel.Player == 0);
            AddExecutor(ExecutorType.Activate, Chaos, () => Ready() && Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled())
                && (Duel.Player == 0 || Respond() || Enemy.BattlingMonster != null));
            AddExecutor(ExecutorType.Activate, Colossus);
            AddExecutor(ExecutorType.Activate, Gustav);
            AddExecutor(ExecutorType.Activate, Released, DefaultCheckWhetherBotCanSearch);
            AddExecutor(ExecutorType.Activate, Hamon, () => Card.Location != CardLocation.Hand
                || !Hand(Released) && !Grave(Released) && Searchable(Released));
            AddExecutor(ExecutorType.Activate, Raviel, () => Card.Location == CardLocation.Hand
                ? DefaultCheckWhetherBotCanSearch() && (!Hand(Uria) || !Hand(Summoner))
                : Ready() && Enemy.GetMonsterCount() >= 2 && Bot.GetFaceupMonsters().Count(c => c.Id == Martyr) >= 2);
            AddExecutor(ExecutorType.Activate, Summoner, SummonerEffect);
            AddExecutor(ExecutorType.Summon, Martyr);
            AddExecutor(ExecutorType.Activate, Martyr, Ready);
            AddExecutor(ExecutorType.Activate, Thunderclap, () => Card.Location != CardLocation.Hand || !Field(Thunderclap));
            AddExecutor(ExecutorType.Activate, Uria, UriaEffect);
            AddExecutor(ExecutorType.Activate, Paradise, ParadiseEffect);
            AddExecutor(ExecutorType.SpSummon, Chaos, () => Enemy.GetMonsterCount() >= 2 || Util.IsTurn1OrMain2());
            AddExecutor(ExecutorType.SpSummon, Gustav, () => Enemy.LifePoints <= 2000 && Pair(10, Uria, Hamon, Raviel));
            AddExecutor(ExecutorType.SpSummon, Varudras, () => !Field(Varudras)
                && (Util.IsTurn1OrMain2() || Field(Uria)) && Pair(10, Uria, Hamon, Raviel));
            AddExecutor(ExecutorType.SpSummon, Reprodocus, LinkMartyrs);
            AddExecutor(ExecutorType.Activate, Reprodocus, LightConversion);
            AddExecutor(ExecutorType.SpSummon, Requiem, () => Field(Reprodocus) && Live(Crimson)
                && Bot.GetFaceupMonsters().Any(c => c.Id == Martyr && c.HasAttribute(CardAttribute.Light))
                && Spend(Martyr));
            AddExecutor(ExecutorType.SpSummon, Quartet, () => Field(Lacrima) && Field(Engraver)
                && Grave(Summoner) && Spend(Reprodocus, Sequence));
            AddExecutor(ExecutorType.Activate, Quartet, RevivePair);
            AddExecutor(ExecutorType.SpSummon, Chorozo, () => Spend(Quartet, Sequence));
            AddExecutor(ExecutorType.Activate, Chorozo, () => Duel.Player == 1 && Enemy.BattlingMonster != null);
            AddExecutor(ExecutorType.SpSummon, Baronne, () => Spend(Chorozo, Engraver));
            AddExecutor(ExecutorType.Activate, Baronne, BaronneEffect);
            // With only two Martyrs, Moon can still start the Fiendsmith line.
            AddExecutor(ExecutorType.SpSummon, Moon, () => !Field(Moon) && !Field(Caesar)
                && Live(Crimson) && Spend(Martyr, Martyr));
            AddFiendsmithRoutes(Martyr, Summoner);
            AddExecutor(ExecutorType.SpSummon, Colossus, () => Field(Summoner) && Spend(Summoner));
            AddExecutor(ExecutorType.Activate, Assault, () => Card.Location == CardLocation.Grave
                || Enemy.GetFaceupMonsters().Any() && (Duel.Player == 0 || Respond() || Duel.Phase >= DuelPhase.BattleStart));
            FinishRoutes();
        }

        private bool LinkMartyrs()
        {
            if (Field(Reprodocus) || !Live(Crimson) || !Field(Summoner)) return false;
            var martyrs = Bot.GetFaceupMonsters().Where(c => c.Id == Martyr).ToList();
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
                if (cardId == Martyr) return available & (Zones.z1 | Zones.z3);
                if (cardId == Reprodocus)
                {
                    if (Bot.MonsterZone[1] != null && Bot.MonsterZone[1].Id == Martyr) return Zones.z5 & available;
                    if (Bot.MonsterZone[3] != null && Bot.MonsterZone[3].Id == Martyr) return Zones.z6 & available;
                }
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        private bool LightConversion()
        {
            if (!Ready() || ActivateDescription != Util.GetStringId(Reprodocus, 1)) return false;
            int linked = Card.Sequence == 5 ? 1 : Card.Sequence == 6 ? 3 : -1;
            if (linked < 0 || Bot.MonsterZone[linked] == null || Bot.MonsterZone[linked].Id != Martyr) return false;
            AI.SelectAttribute(CardAttribute.Light);
            return true;
        }

        private bool RevivePair()
        {
            if (!Ready() || !Grave(Sequence) || !Grave(Summoner)) return false;
            AI.SelectCard(Sequence, Summoner);
            return true;
        }

        private bool BaronneEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(Baronne, 1)) return Respond();
            if (ActivateDescription != Util.GetStringId(Baronne, 0)) return false;
            ClientCard target = Util.GetBestEnemyCard();
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool SummonerEffect()
        {
            if (Card.Location == CardLocation.Hand) return Beasts.Any(Hand) || Hand(Martyr) && !Field(Martyr);
            if (Card.Location == CardLocation.Grave) return Beasts.Any(Grave) || !Field(Martyr) && Grave(Martyr);
            // The fourth main zone must stay free until Quartet revives both targets.
            if (!Ready() || !Beasts.Any(Hand) && !Beasts.Any(Grave)) return false;
            if (Hand(Uria) && !Hand(Assault) && Field(Caesar) && Searchable(Assault)) return false;
            if (!Field(Caesar) && (Field(Lacrima) || Field(Baronne) || Field(Reprodocus) || Field(Sequence) || Field(Quartet) || Field(Chorozo)
                || Field(Moon) || Bot.GetFaceupMonsters().Count(c => c.Id == Martyr) >= 2)) return false;
            ClientCard cost = Bot.Hand.Where(c => c.Id != Assault).OrderBy(DiscardRank).FirstOrDefault();
            if (cost == null) return false;
            AI.SelectCard(cost);
            return true;
        }

        private bool UriaEffect()
        {
            if (Card.Location == CardLocation.Hand)
                return Searchable(Assault) && (Grave(Summoner) && !Field(Reprodocus) && !Field(Quartet)
                    || Field(Summoner) && Field(Caesar)
                    || Hand(Summoner) && !Hand(Raviel));
            ClientCard target = Util.GetBestEnemySpell();
            if (target == null || !Ready()) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool ParadiseEffect()
        {
            if (Card.Location == CardLocation.Hand || !Card.IsFaceup()) return !Field(Paradise);
            if (ActivateDescription == Util.GetStringId(Paradise, 1)) return DefaultCheckWhetherBotCanDraw();
            // The second Paradise conversion trades the returned Link bodies for
            // Raviel when the trap is already covered or the Synchro line is unavailable.
            if (Field(Quartet) && Field(Sequence) && Field(Engraver) && Field(Lacrima)
                && Bot.HasInDeck(Raviel) && (Hand(Assault) && Hand(Uria) || !Bot.HasInExtra(Chorozo) || !Bot.HasInExtra(Baronne)))
                return true;
            return Bot.GetMonsterCount() < 5 && Bot.GetSpells().Count(c => c.IsFaceup() && c.Id == Thunderclap) == 3;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Varudras, 3)) return EnemyBoard();
            return base.OnSelectYesNo(desc);
        }

        private static int DiscardRank(ClientCard card)
        {
            if (card.IsCode(Thunderclap, Engraver, Released)) return 0;
            if (card.IsCode(Martyr, Summoner, Raviel, Uria)) return 3;
            if (card.IsCode(Paradise, Hamon, Assault)) return 2;
            return 1;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == Released && hint == HintMsg.AddToHand && cards.Any(c => c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, Hand(Raviel) ? Uria : Raviel, Hand(Summoner) ? Hamon : Summoner, Martyr, Uria, Hamon);
            if (source == Raviel && hint == HintMsg.AddToHand && cards.Any(c => c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, !Hand(Released) && !Grave(Released) && !Hand(Hamon) ? Hamon
                    : !Hand(Summoner) ? Summoner : !Hand(Martyr) ? Martyr : Uria, Hamon);
            if (source == Hamon && hint == HintMsg.AddToHand && cards.Any(c => c.Location == CardLocation.Deck)) return Prefer(cards, min, max, Released, Paradise);
            if (source == Martyr && hint == HintMsg.ToField)
                return Prefer(cards, min, max, Field(Thunderclap) ? Paradise : Thunderclap, Paradise);
            if (source == Paradise)
            {
                if (hint == HintMsg.ToGrave) return Prefer(cards, min, max, Thunderclap, Quartet, Engraver, Sequence);
                if (hint == HintMsg.SpSummon && Field(Summoner) && Field(Lacrima)) return Prefer(cards, min, max, Raviel);
                if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, !Field(Martyr) ? Martyr : Summoner, Hamon, Raviel);
            }
            if ((source == Summoner || source == Assault) && hint == HintMsg.SpSummon)
                return Prefer(cards, min, max, Field(Caesar) && Grave(Uria) ? Uria : Raviel, Hamon, Uria, Martyr, Chaos);
            if ((source == Released || source == Uria || source == Summoner || source == Raviel || source == Hamon)
                && cards.Count > 0 && cards.All(c => c.Location == CardLocation.Hand) && hint != HintMsg.SpSummon)
            {
                if (source == Summoner) return Prefer(cards, min, max, Summoner);
                if (source == Uria) return Prefer(cards, min, max, Uria);
                if (source == Hamon) return Prefer(cards, min, max, Hamon);
                if (max > 0 && min <= max && min <= cards.Count)
                    return cards.OrderBy(DiscardRank).Take(min > 0 ? min : 1).ToList();
            }
            if (hint == HintMsg.Disable || hint == HintMsg.Destroy) return Threat(cards, min, max);
            return base.SelectRoute(source, cards, min, max, hint, cancelable);
        }
    }
}
