using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("AncientGear", "AI_AncientGear")]
    public class AncientGearExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Statue = 32762201; // Ancient Gear Statue
            public const int Wyvern = 17663375; // Ancient Gear Wyvern
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int Tanker = 91098230; // Ancient Gear Tanker
            public const int Dark = 64603182; // Ancient Gear Dark Golem
            public const int Golem = 83104731; // Ancient Gear Golem
            public const int Box = 60953949; // Ancient Gear Box
            public const int Hound = 42878636; // Ancient Gear Hunting Hound
            public const int Babel = 45116390; // Heavy Armored Knight Babeldecker

            // Spell Cards
            public const int Fortress = 70147689; // Ancient Gear Fortress
            public const int Advance = 4064925; // Ancient Gear Advance
            public const int Catapult = 44052074; // Ancient Gear Catapult
            public const int Fusion = 64061284; // Ancient Gear Fusion
            public const int Town = 37694547; // Geartown
            public const int Urgent = 25274141; // Urgent Schedule
            public const int Exceptional = 52782439; // Exceptional Schedule
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Giant = 51788412; // Chaos Ancient Gear Giant
            public const int Ultimate = 12652643; // Ultimate Ancient Gear Golem
            public const int Megaton = 37663536; // Ancient Gear Megaton Golem
            public const int Howitzer = 87182127; // Ancient Gear Howitzer
            public const int Ballista = 10547580; // Ancient Gear Ballista
            public const int Knight = 41739381; // Clockwork Knight
            public const int Gigant = 28912357; // Gear Gigant X
        }

        public AncientGearExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Dark, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Wyvern, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Box, () => DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Tanker, TankerEffect);
            AddExecutor(ExecutorType.Activate, CardId.Fortress);
            AddExecutor(ExecutorType.Activate, CardId.Howitzer);
            AddExecutor(ExecutorType.Activate, CardId.Megaton);
            AddExecutor(ExecutorType.Activate, CardId.Ultimate);
            AddExecutor(ExecutorType.Activate, CardId.Town, () => Card.Location == CardLocation.Grave || !Field(CardId.Town));
            AddExecutor(ExecutorType.Activate, CardId.Statue, () => Ready() && (Live(CardId.Dark) || Live(CardId.Golem)));
            AddExecutor(ExecutorType.Activate, CardId.Fusion, () => Field(CardId.Golem) || Field(CardId.Dark));
            AddExecutor(ExecutorType.Activate, CardId.Catapult, CatapultEffect);
            AddExecutor(ExecutorType.Activate, CardId.Advance, AdvanceEffect);
            AddExecutor(ExecutorType.Activate, CardId.Exceptional, () => Card.Location != CardLocation.Grave && Searchable(CardId.Urgent));
            AddExecutor(ExecutorType.SpSummon, CardId.Statue);
            AddExecutor(ExecutorType.Activate, CardId.Urgent, () => Card.Location != CardLocation.Grave && !Field(CardId.Dark));
            AddExecutor(ExecutorType.SpSummon, CardId.Knight, RecoverStatue);
            AddExecutor(ExecutorType.Activate, CardId.Knight, () => Grave(CardId.Statue) && Field(CardId.Babel));
            AddExecutor(ExecutorType.Summon, CardId.Dark, () => Bot.GetMonsterCount() == 0);
            AddExecutor(ExecutorType.Summon, CardId.Tanker, () => Hand(CardId.Dark) || (Enemy.GetMonsterCount() > 0 && Grave(CardId.Dark)));
            AddExecutor(ExecutorType.Summon, CardId.Wyvern);
            AddExecutor(ExecutorType.Summon, CardId.Statue);
            AddExecutor(ExecutorType.Summon, CardId.Tanker);
            AddExecutor(ExecutorType.Summon, CardId.Hound);
            AddExecutor(ExecutorType.Activate, CardId.Hound, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Fusion);
            AddExecutor(ExecutorType.SpSummon, CardId.Ballista, BallistaSummon);
            AddExecutor(ExecutorType.Activate, CardId.Ballista, () => ActivateDescription == Util.GetStringId(CardId.Ballista, 0)
                || Field(CardId.Town) || Field(CardId.Fortress));
            AddExecutor(ExecutorType.SpSummon, CardId.Gigant, () => Pair(4, CardId.Box, CardId.Tanker, CardId.Wyvern));
            AddExecutor(ExecutorType.Activate, CardId.Gigant, () => DefaultCheckWhetherBotCanSearch());
            FinishRoutes();
        }

        public override bool OnSelectHand() { return false; }

        private bool TankerEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Tanker, 1))
                return Field(CardId.Town) || (Field(CardId.Fortress) && (Grave(CardId.Dark) || Hand(CardId.Dark)));
            return true;
        }

        private bool CatapultEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return Field(CardId.Town) && !Field(CardId.Dark);
            return Field(CardId.Town) || Field(CardId.Advance) || Field(CardId.Fortress);
        }

        private bool AdvanceEffect()
        {
            if (ActivateDescription != Util.GetStringId(CardId.Advance, 0))
                return !Field(CardId.Advance) && DefaultCheckWhetherBotCanSearch();
            // The Wyvern line clears our only body so Catapult becomes legal.
            return Bot.GetMonsterCount() == 1 && (Field(CardId.Wyvern) || Field(CardId.Box) || Field(CardId.Tanker))
                && (Hand(CardId.Catapult) || Hand(CardId.Dark) || Hand(CardId.Golem)) && DefaultCheckWhetherBotCanDraw();
        }

        private bool RecoverStatue()
        {
            ClientCard spent = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Statue) && c.IsDisabled());
            if (spent == null || !Field(CardId.Babel)) return false;
            AI.SelectMaterials(spent);
            return true;
        }

        private bool BallistaSummon()
        {
            List<ClientCard> spent = Bot.GetFaceupMonsters()
                .Where(c => c.IsCode(CardId.Box, CardId.Wyvern, CardId.Tanker, CardId.Statue, CardId.Hound, CardId.Babel))
                .OrderBy(c => c.Attack).Take(2).ToList();
            if (spent.Count < 2 || DefaultCanDealMoreDamageSeparately(spent)) return false;
            AI.SelectMaterials(spent);
            return true;
        }

        private IList<ClientCard> GolemSearch(IList<ClientCard> cards, int min, int max)
        {
            int[] priorities = { CardId.Fusion, CardId.Tanker, CardId.Fortress, CardId.Advance, CardId.Town, CardId.Wyvern, CardId.Box };
            List<ClientCard> result = cards.Where(c => c.Controller == 0 && priorities.Contains(c.Id))
                .OrderBy(c => Hand(c.Id) || Field(c.Id)).ThenBy(c => Array.IndexOf(priorities, c.Id))
                .GroupBy(c => c.Id).Select(g => g.First()).Take(Math.Min(2, max)).ToList();
            return result.Count >= min && result.Count > 0 ? result : null;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.Dark && hint == HintMsg.AddToHand)
                return GolemSearch(cards, min, max);
            if (source == CardId.Dark && hint == HintMsg.Discard)
            {
                List<ClientCard> spare = cards.Where(c => c.Controller == 0).OrderBy(c => c.IsCode(CardId.Fusion))
                    .ThenBy(c => c.IsCode(CardId.Tanker)).ThenBy(c => c.IsCode(CardId.Fortress))
                    .ThenByDescending(c => Bot.Hand.Count(h => h.Id == c.Id)).Take(min).ToList();
                return spare.Count == min ? spare : null;
            }
            if (source == CardId.Advance && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(CardId.Catapult) || Field(CardId.Dark) ? CardId.Fortress : CardId.Catapult, CardId.Fusion, CardId.Catapult);
            if (source == CardId.Wyvern || source == CardId.Gigant || source == CardId.Box)
                return Prefer(cards, min, max, Field(CardId.Dark) ? CardId.Fusion : CardId.Advance, CardId.Statue, CardId.Tanker, CardId.Box);
            if (source == CardId.Ballista && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, CardId.Town, CardId.Tanker, CardId.Wyvern, CardId.Box);
            if (source == CardId.Ballista && cards.Any(c => c.Controller == 1))
                return Threat(cards, min, max);
            if ((source == CardId.Catapult || source == CardId.Tanker || source == CardId.Ballista) && hint != HintMsg.SpSummon)
                return Prefer(cards, min, max, CardId.Town, CardId.Advance, CardId.Fortress);
            if (source == CardId.Urgent || source == CardId.Knight)
                return Prefer(cards, min, max, CardId.Statue, CardId.Babel, CardId.Wyvern, CardId.Golem);
            if (source == CardId.Statue || source == CardId.Catapult || source == CardId.Tanker || source == CardId.Town
                || source == CardId.Fortress || source == CardId.Howitzer)
                return Prefer(cards, min, max, CardId.Dark, CardId.Golem, CardId.Wyvern, CardId.Tanker);
            if (source == CardId.Hound || source == CardId.Fusion || source == CardId.Megaton)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, CardId.Giant, CardId.Ultimate, CardId.Megaton, CardId.Howitzer);
                // Fusion needs an on-field Golem to unlock deck materials. Leave the
                // Tanker in hand for the follow-up summon after the Fusion resolves.
                if (hint == HintMsg.FusionMaterial)
                {
                    List<ClientCard> materials = cards.Where(c => c.Controller == 0)
                        .OrderByDescending(c => c.Location == CardLocation.MonsterZone && c.CurrentCode == CardId.Golem)
                        .ThenByDescending(c => c.Location == CardLocation.Deck)
                        .ThenBy(c => c.IsCode(CardId.Tanker)).ThenBy(c => c.Attack).Take(Math.Max(1, min)).ToList();
                    return materials.Count >= min && materials.Count <= max ? materials : null;
                }
            }
            return null;
        }
    }
}
