using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("AncientGear", "AI_AncientGear")]
    public class AncientGearExecutor : RouteExecutor
    {
        private const int Statue = 32762201;
        private const int Wyvern = 17663375;
        private const int Fortress = 70147689;
        private const int Tanker = 91098230;
        private const int Dark = 64603182;
        private const int Golem = 83104731;
        private const int Box = 60953949;
        private const int Hound = 42878636;
        private const int Advance = 4064925;
        private const int Catapult = 44052074;
        private const int Fusion = 64061284;
        private const int Town = 37694547;
        private const int Urgent = 25274141;
        private const int Exceptional = 52782439;
        private const int Babel = 45116390;
        private const int Giant = 51788412;
        private const int Ultimate = 12652643;
        private const int Megaton = 37663536;
        private const int Howitzer = 87182127;
        private const int Ballista = 10547580;
        private const int Knight = 41739381;
        private const int Gigant = 28912357;

        public AncientGearExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Dark, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Wyvern, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Box, () => DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Tanker, TankerEffect);
            AddExecutor(ExecutorType.Activate, Fortress);
            AddExecutor(ExecutorType.Activate, Howitzer);
            AddExecutor(ExecutorType.Activate, Megaton);
            AddExecutor(ExecutorType.Activate, Ultimate);
            AddExecutor(ExecutorType.Activate, Town, () => Card.Location == CardLocation.Grave || !Field(Town));
            AddExecutor(ExecutorType.Activate, Statue, () => Ready() && (Live(Dark) || Live(Golem)));
            AddExecutor(ExecutorType.Activate, Fusion, () => Field(Golem) || Field(Dark));
            AddExecutor(ExecutorType.Activate, Catapult, CatapultEffect);
            AddExecutor(ExecutorType.Activate, Advance, AdvanceEffect);
            AddExecutor(ExecutorType.Activate, Exceptional, () => Card.Location != CardLocation.Grave && Searchable(Urgent));
            AddExecutor(ExecutorType.SpSummon, Statue);
            AddExecutor(ExecutorType.Activate, Urgent, () => Card.Location != CardLocation.Grave && !Field(Dark));
            AddExecutor(ExecutorType.SpSummon, Knight, RecoverStatue);
            AddExecutor(ExecutorType.Activate, Knight, () => Grave(Statue) && Field(Babel));
            AddExecutor(ExecutorType.Summon, Dark, () => Bot.GetMonsterCount() == 0);
            AddExecutor(ExecutorType.Summon, Tanker, () => Hand(Dark) || (Enemy.GetMonsterCount() > 0 && Grave(Dark)));
            AddExecutor(ExecutorType.Summon, Wyvern);
            AddExecutor(ExecutorType.Summon, Statue);
            AddExecutor(ExecutorType.Summon, Tanker);
            AddExecutor(ExecutorType.Summon, Hound);
            AddExecutor(ExecutorType.Activate, Hound, Ready);
            AddExecutor(ExecutorType.Activate, Fusion);
            AddExecutor(ExecutorType.SpSummon, Ballista, BallistaSummon);
            AddExecutor(ExecutorType.Activate, Ballista, () => ActivateDescription == Util.GetStringId(Ballista, 0)
                || Field(Town) || Field(Fortress));
            AddExecutor(ExecutorType.SpSummon, Gigant, () => Pair(4, Box, Tanker, Wyvern));
            AddExecutor(ExecutorType.Activate, Gigant, () => DefaultCheckWhetherBotCanSearch());
            FinishRoutes();
        }

        public override bool OnSelectHand() { return false; }

        private bool TankerEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(Tanker, 1))
                return Field(Town) || (Field(Fortress) && (Grave(Dark) || Hand(Dark)));
            return true;
        }

        private bool CatapultEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return Field(Town) && !Field(Dark);
            return Field(Town) || Field(Advance) || Field(Fortress);
        }

        private bool AdvanceEffect()
        {
            if (ActivateDescription != Util.GetStringId(Advance, 0))
                return !Field(Advance) && DefaultCheckWhetherBotCanSearch();
            // The Wyvern line clears our only body so Catapult becomes legal.
            return Bot.GetMonsterCount() == 1 && (Field(Wyvern) || Field(Box) || Field(Tanker))
                && (Hand(Catapult) || Hand(Dark) || Hand(Golem)) && DefaultCheckWhetherBotCanDraw();
        }

        private bool RecoverStatue()
        {
            ClientCard spent = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(Statue) && c.IsDisabled());
            if (spent == null || !Field(Babel)) return false;
            AI.SelectMaterials(spent);
            return true;
        }

        private bool BallistaSummon()
        {
            List<ClientCard> spent = Bot.GetFaceupMonsters()
                .Where(c => c.IsCode(Box, Wyvern, Tanker, Statue, Hound, Babel))
                .OrderBy(c => c.Attack).Take(2).ToList();
            if (spent.Count < 2 || DefaultCanDealMoreDamageSeparately(spent)) return false;
            AI.SelectMaterials(spent);
            return true;
        }

        private IList<ClientCard> GolemSearch(IList<ClientCard> cards, int min, int max)
        {
            int[] priorities = { Fusion, Tanker, Fortress, Advance, Town, Wyvern, Box };
            List<ClientCard> result = cards.Where(c => c.Controller == 0 && priorities.Contains(c.Id))
                .OrderBy(c => Hand(c.Id) || Field(c.Id)).ThenBy(c => Array.IndexOf(priorities, c.Id))
                .GroupBy(c => c.Id).Select(g => g.First()).Take(Math.Min(2, max)).ToList();
            return result.Count >= min && result.Count > 0 ? result : null;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == Dark && hint == HintMsg.AddToHand)
                return GolemSearch(cards, min, max);
            if (source == Dark && hint == HintMsg.Discard)
            {
                List<ClientCard> spare = cards.Where(c => c.Controller == 0).OrderBy(c => c.IsCode(Fusion))
                    .ThenBy(c => c.IsCode(Tanker)).ThenBy(c => c.IsCode(Fortress))
                    .ThenByDescending(c => Bot.Hand.Count(h => h.Id == c.Id)).Take(min).ToList();
                return spare.Count == min ? spare : null;
            }
            if (source == Advance && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Hand(Catapult) || Field(Dark) ? Fortress : Catapult, Fusion, Catapult);
            if (source == Wyvern || source == Gigant || source == Box)
                return Prefer(cards, min, max, Field(Dark) ? Fusion : Advance, Statue, Tanker, Box);
            if (source == Ballista && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Town, Tanker, Wyvern, Box);
            if (source == Ballista && cards.Any(c => c.Controller == 1))
                return Threat(cards, min, max);
            if ((source == Catapult || source == Tanker || source == Ballista) && hint != HintMsg.SpSummon)
                return Prefer(cards, min, max, Town, Advance, Fortress);
            if (source == Urgent || source == Knight)
                return Prefer(cards, min, max, Statue, Babel, Wyvern, Golem);
            if (source == Statue || source == Catapult || source == Tanker || source == Town
                || source == Fortress || source == Howitzer)
                return Prefer(cards, min, max, Dark, Golem, Wyvern, Tanker);
            if (source == Hound || source == Fusion || source == Megaton)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, Giant, Ultimate, Megaton, Howitzer);
                // Fusion needs an on-field Golem to unlock deck materials. Leave the
                // Tanker in hand for the follow-up summon after the Fusion resolves.
                if (hint == HintMsg.FusionMaterial)
                {
                    List<ClientCard> materials = cards.Where(c => c.Controller == 0)
                        .OrderByDescending(c => c.Location == CardLocation.MonsterZone && c.CurrentCode == Golem)
                        .ThenByDescending(c => c.Location == CardLocation.Deck)
                        .ThenBy(c => c.IsCode(Tanker)).ThenBy(c => c.Attack).Take(Math.Max(1, min)).ToList();
                    return materials.Count >= min && materials.Count <= max ? materials : null;
                }
            }
            return null;
        }
    }
}
