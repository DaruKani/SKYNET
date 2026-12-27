using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Springans", "AI_Springans")]
    public class SpringansExecutor : RouteExecutor
    {
        private const int Ratpier = 78872731, Barrage = 46060017, Tenki = 57103969;
        private const int Drident = 48905153, Broadbull = 85115440, Tigermortar = 11510448;
        private const int Fraktall = 87209160, Kitt = 56196385, Nervall = 14816857, Kerass = 50810455;
        private const int Hammer = 92269002, Ferrijit = 26847978, Bearbrumm = 47163170;
        private const int Shuraig = 99726621, Elf = 27381364, SpringKitt = 19304410;
        private const int Rockey = 20424878, Brothers = 67436768, Captain = 29601381;
        private const int Golgonda = 60884672, Booty = 7496001, Watch = 23499963, Tally = 9175957;
        private const int Merrymaker = 48285768, Champion = 11132674, GungHo = 4079728;
        private const int Regulus = 10604644, Twins = 45852939, Zexal = 41522092;

        public SpringansExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Regulus, () => Ready() && Card.Location == CardLocation.MonsterZone && Respond());
            AddExecutor(ExecutorType.Activate, Zexal, () => Ready() && Respond() && Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Activate, Hammer, HammerAmbush);
            AddExecutor(ExecutorType.Activate, Shuraig, () => Ready() && (Card.Location == CardLocation.Grave
                ? DefaultCheckWhetherBotCanSearch() : EnemyBoard()));
            AddExecutor(ExecutorType.Activate, Elf, () => Ready() && Duel.Player == 1 && Enemy.GetMonsterCount() > 0);

            // Ratpier confers a separate ignition effect on each Beast-Warrior
            // Xyz host. A native Drident pop must not consume the first Rat.
            AddExecutor(ExecutorType.Activate, Tenki, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Summon, Ratpier, () => !Field(Champion) && !Field(Ratpier));
            AddExecutor(ExecutorType.Activate, Ratpier, () => Ready() && Bot.HasInDeck(Barrage));
            AddExecutor(ExecutorType.Activate, Barrage, UseBarrage);
            AddExecutor(ExecutorType.SpSummon, Drident, () => !Field(Champion) && UseBody(Ratpier));
            AddExecutor(ExecutorType.Activate, Drident, ZooEffect);
            AddExecutor(ExecutorType.SpSummon, Broadbull, () => UseBody(Drident));
            AddExecutor(ExecutorType.Activate, Broadbull, ZooEffect);
            AddExecutor(ExecutorType.SpSummon, Tigermortar, () => Field(Broadbull) && Live(Ratpier) && UseBody(Ratpier));
            AddExecutor(ExecutorType.Activate, Tigermortar, ZooEffect);
            AddExecutor(ExecutorType.Activate, Fraktall, () => Card.Location == CardLocation.Hand && Field(Broadbull) && TriBrigadeEffect());
            AddExecutor(ExecutorType.SpSummon, Ferrijit, () => UseBodies(Broadbull, Tigermortar));
            AddExecutor(ExecutorType.Activate, Ferrijit, FerrijitEffect);

            AddExecutor(ExecutorType.Activate, Merrymaker, MerryEffect);
            AddExecutor(ExecutorType.Activate, Rockey, SpringMonster);
            AddExecutor(ExecutorType.Activate, Brothers, SpringMonster);
            AddExecutor(ExecutorType.Activate, Captain, SpringMonster);
            AddExecutor(ExecutorType.SpSummon, Champion, () => !Field(Champion) && UseBody(Merrymaker));
            AddExecutor(ExecutorType.Activate, Champion, ChampionEffect);
            AddExecutor(ExecutorType.Activate, Tally, TallyEffect);
            AddExecutor(ExecutorType.SpSummon, GungHo, GungHoSummon);
            AddExecutor(ExecutorType.Activate, GungHo, GungHoEffect);
            AddExecutor(ExecutorType.Activate, SpringKitt, SpringKittEffect);
            AddExecutor(ExecutorType.SpSummon, Broadbull, () => Field(GungHo) && !Field(Merrymaker)
                && !Field(Bearbrumm) && Pair(4, SpringKitt, Rockey));
            AddExecutor(ExecutorType.SpSummon, Twins, TwinsSummon);
            AddExecutor(ExecutorType.Activate, Twins, () => Ready() && (Card.Location == CardLocation.Grave
                || Enemy.GetMonsterCount() > 1 && !Field(GungHo) && !Field(Merrymaker)));

            AddExecutor(ExecutorType.Activate, Golgonda, GolgondaEffect);
            AddExecutor(ExecutorType.Activate, Booty, BootyEffect);
            AddExecutor(ExecutorType.Activate, Watch, () => Ready() && !Field(Champion) && DefaultCheckWhetherBotCanSearch());

            AddExecutor(ExecutorType.Activate, Fraktall, TriBrigadeEffect);
            AddExecutor(ExecutorType.Activate, Kitt, TriBrigadeEffect);
            AddExecutor(ExecutorType.Activate, Nervall, TriBrigadeEffect);
            AddExecutor(ExecutorType.Activate, Kerass, TriBrigadeEffect);
            AddExecutor(ExecutorType.Summon, Fraktall, () => !Field(Fraktall) && !Field(Ferrijit));
            AddExecutor(ExecutorType.SpSummon, Bearbrumm, () => UseBodies(Shuraig, Ferrijit)
                || Field(Champion) && UseBodies(Shuraig, Fraktall));
            AddExecutor(ExecutorType.SpSummon, Zexal, FutureSummon);
            AddExecutor(ExecutorType.Activate, Regulus, () => Ready() && Card.Location == CardLocation.Hand
                && !Field(Regulus) && (!Field(GungHo) || Field(Zexal) || !Field(Merrymaker)));
            AddExecutor(ExecutorType.Activate, Bearbrumm, BearbrummEffect);
            AddExecutor(ExecutorType.SpSummon, Merrymaker, () => !Field(Champion)
                && Pair(4, Fraktall, Ratpier, Rockey, Brothers, SpringKitt));
            AddExecutor(ExecutorType.SpSummon, Elf, ElfSummon);

            AddExecutor(ExecutorType.Summon, Rockey, NormalSpringans);
            AddExecutor(ExecutorType.Summon, Brothers, NormalSpringans);
            AddExecutor(ExecutorType.Summon, SpringKitt, NormalSpringans);
            AddExecutor(ExecutorType.Summon, Kitt, () => TriFuel() >= 2 && !Field(Elf));
            AddExecutor(ExecutorType.Summon, Nervall, () => TriFuel() >= 2 && !Field(Elf));
            AddExecutor(ExecutorType.Summon, Kerass, () => TriFuel() >= 2 && !Field(Elf));
            AddExecutor(ExecutorType.SpellSet, Hammer, () => !Bot.HasInSpellZone(Hammer));
            FinishRoutes();
        }

        // All predictions are one decision deep. Successful bodies, materials
        // and zones are always re-read after each response or interruption.
        private ClientCard Body(int id)
        {
            return Bot.GetFaceupMonsters().FirstOrDefault(c => c.CurrentCode == id);
        }

        private bool UseBody(int id)
        {
            ClientCard body = Body(id);
            if (body == null) return false;
            AI.SelectMaterials(body);
            return true;
        }

        private bool UseBodies(int firstId, int secondId)
        {
            ClientCard first = Body(firstId);
            ClientCard second = Body(secondId);
            if (first == null || second == null || first == second) return false;
            AI.SelectMaterials(new[] { first, second });
            return true;
        }

        private bool GungHoSummon()
        {
            return Field(Champion) && (UseBodies(Rockey, SpringKitt) || UseBodies(Brothers, SpringKitt)
                || UseBodies(Rockey, Brothers));
        }

        private bool TwinsSummon()
        {
            if (!Field(GungHo) || !Field(Merrymaker) || !Field(Champion)) return false;
            // Put a Machine in the GY for the hand summon of Regulus.
            return Hand(Regulus) ? UseBodies(Rockey, GungHo) : UseBodies(Rockey, Merrymaker);
        }

        private bool FutureSummon()
        {
            if (Field(Zexal)) return false;
            if (Field(Champion) && (UseBodies(Twins, Merrymaker) || UseBodies(Twins, GungHo)
                || UseBodies(GungHo, Broadbull) || UseBodies(GungHo, Merrymaker))) return true;
            return !Hand(Fraktall) && !Field(Ferrijit) && UseBodies(Broadbull, Tigermortar);
        }

        private bool ElfSummon()
        {
            if (!Field(Champion) || !Field(Bearbrumm) || Hand(Regulus)) return false;
            return UseBodies(Bearbrumm, SpringKitt) || UseBodies(Bearbrumm, Kerass) || UseBodies(Bearbrumm, Kitt);
        }

        private bool UseBarrage()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Field(Drident) || Field(Broadbull) || Field(Tigermortar);
            return !Field(Ratpier) && !Field(Drident) && !Field(Champion) && !Field(Broadbull) && Bot.HasInDeck(Ratpier);
        }

        private bool ZooEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(Ratpier, 1)) return Live(Ratpier);
            if (Card.IsCode(Tigermortar))
                return Grave(Ratpier) && Live(Ratpier) && !Card.Overlays.Contains(Ratpier) && Field(Broadbull);
            if (Card.IsCode(Broadbull)) return DefaultCheckWhetherBotCanSearch();
            if (Card.IsCode(Drident))
                return (!Card.Overlays.Contains(Ratpier) || !Live(Ratpier) || Duel.Player == 1)
                    && (Enemy.GetFaceupMonsters().Count > 0 || Enemy.GetSpells().Any(c => c.IsFaceup()));
            return false;
        }

        private bool GolgondaEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(Golgonda) && !Field(Champion) && !Field(Ferrijit) && !Field(Bearbrumm);
            if (ActivateDescription == Util.GetStringId(Golgonda, 1)) return Enemy.GetMonsterCount() > 0;
            return !Field(Champion) && !Field(Merrymaker) && !Field(Bearbrumm) && Bot.HasInExtra(Merrymaker);
        }

        private bool BootyEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(Booty, 0) && Card.Location == CardLocation.SpellZone
                && Card.IsFaceup()) return Enemy.GetFaceupMonsters().Count > 0;
            return !Field(Champion) && !Field(Golgonda) && !Hand(Golgonda) && !Field(Ferrijit) && !Field(Bearbrumm);
        }

        private bool MerryEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(Merrymaker, 1))
                return Duel.Player == 1 && (Util.IsChainTarget(Card) || Enemy.GetMonsterCount() > 0);
            return Bot.HasInDeck(Rockey, Brothers, Captain, SpringKitt);
        }

        private bool SpringMonster()
        {
            if (!Ready()) return false;
            if (Card.IsCode(Rockey) && ActivateDescription == Util.GetStringId(Rockey, 0))
                return Grave(SpringKitt) || !Field(Champion) && (Grave(Golgonda) || Grave(Brothers) || Grave(Captain));
            if (Card.IsCode(Brothers) && ActivateDescription == Util.GetStringId(Brothers, 0))
                return !Field(Merrymaker) || Field(Champion);
            if (Card.IsCode(Captain) && ActivateDescription == Util.GetStringId(Captain, 1))
                return Duel.Player == 1 && (Enemy.GetFaceupMonsters().Count > 0 || Enemy.GetSpells().Any(c => c.IsFaceup()));
            if (Card.Location == CardLocation.MonsterZone || Field(Champion)) return false;
            ClientCard merry = Body(Merrymaker);
            return merry != null && (Card.IsCode(Rockey) || merry.OverlayCount == 0
                || Card.IsCode(Captain) && Card.Location == CardLocation.Grave);
        }

        private bool ChampionEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(Champion, 2))
                return EnemyBoard() || Duel.Player == 0 && Field(Golgonda);
            return DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(Tally, Regulus, SpringKitt);
        }

        private bool TallyEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Enemy.GetFaceupMonsters().Any(c => c.OverlayCount > 0) || Field(Champion) && EnemyBoard();
            if (!DefaultCheckWhetherBotCanSearch() || Duel.GetCurrentChainCard() != null) return false;
            ClientCard champion = Body(Champion);
            if (champion != null) return champion.OverlayCount > 0 && !Field(GungHo);
            return Duel.Player == 0 && !Field(Merrymaker) && !Field(Drident)
                && (Field(Golgonda) && !Bot.Hand.Any(c => c != Card && c.IsCode(Watch, Booty, Rockey, Brothers, Captain, SpringKitt))
                || Bot.GetFaceupMonsters().Any(c => c.Level == 4 && c.IsCode(Fraktall, Rockey, Brothers)));
        }

        private bool GungHoEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(GungHo, 0))
                return Card.Location == CardLocation.Grave || Card.OverlayCount < 2;
            return Card.Location == CardLocation.MonsterZone && Card.OverlayCount >= 2;
        }

        private bool SpringKittEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Field(GungHo) || !Field(Merrymaker) && !Field(Champion);
            if (Card.Location != CardLocation.Hand || Field(SpringKitt) || Field(Merrymaker) && !Field(GungHo)) return false;
            return Field(GungHo) || Field(Zexal) || !Field(Champion) && (Field(Rockey) || Field(Brothers)
                || Field(Fraktall) && !Field(Bearbrumm) && TriFuel() < 2);
        }

        private bool NormalSpringans()
        {
            return !Field(Elf) && (Bot.GetFaceupMonsters().Any(c => c.Level == 4)
                || Hand(SpringKitt) || Card.IsCode(Rockey) && Grave(SpringKitt) || Bot.GetMonsterCount() == 0);
        }

        private static bool IsTri(ClientCard c)
        {
            return c.IsCode(Fraktall, Kitt, Nervall, Kerass, SpringKitt, Hammer, Ferrijit, Shuraig, Bearbrumm);
        }

        private int TriFuel()
        {
            return Bot.Graveyard.Count(c => c.IsCode(Ratpier, Broadbull, Drident, Tigermortar)
                || IsTri(c) && !c.IsCode(Hammer));
        }

        private bool TriBrigadeEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Card.IsCode(Kitt) ? Bot.HasInDeck(Nervall, SpringKitt) : DefaultCheckWhetherBotCanSearch();
            if (Card.Location == CardLocation.Hand)
            {
                if (Card.IsCode(Kerass)) return !Field(Elf) && !Field(Bearbrumm) && !Field(Fraktall) && TriFuel() > 0;
                return Card.IsCode(Fraktall) && Bot.HasInDeck(Kitt, Nervall) && !Field(Bearbrumm);
            }
            if (Card.IsCode(Fraktall) && ActivateDescription != Util.GetStringId(Fraktall, 1)) return false;
            return TriFuel() >= 2 && !Field(Bearbrumm) && !Field(Shuraig) && !Field(Elf);
        }

        private bool FerrijitEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Bot.Deck.Count > 1 && DefaultCheckWhetherBotCanDraw();
            return !Field(Fraktall) && (Hand(Fraktall) || Hand(Kerass) || Hand(SpringKitt) || Hand(Kitt));
        }

        private bool BearbrummEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Searchable(Hammer) && Bot.Hand.Count > 0 && !Hand(Hammer);
            if (Bot.Hand.Count < 2 || Field(SpringKitt) || Field(Elf)) return false;
            if (Field(Champion)) return Field(Zexal) && Bot.Banished.Any(c => c.IsCode(SpringKitt, Kerass, Kitt));
            return Field(Fraktall) && !Field(Ratpier) && Bot.Banished.Any(c => c.IsCode(Fraktall, Ratpier));
        }

        private bool HammerAmbush()
        {
            if (!Ready() || Duel.Player != 1 || !EnemyBoard()) return false;
            int fuel = Bot.Graveyard.Count(IsTri);
            // Standard demands the exact Link Rating, four for Shuraig.
            return fuel >= 4 && Bot.HasInExtra(Shuraig)
                || fuel >= 2 && (Util.IsChainTarget(Card) || Duel.Phase == DuelPhase.End);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                if (cardId == Elf || cardId == Ferrijit || cardId == Bearbrumm || cardId == Shuraig)
                {
                    if ((available & 32) != 0) return 32;
                    if ((available & 64) != 0) return 64;
                }
                // Keep extra zones and Ferrijit's left diagonal clear for Links.
                foreach (int zone in new[] { 8, 2, 16, 4, 1 })
                    if ((available & zone) != 0) return zone;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Tally, 1))
            {
                ClientCard champion = Body(Champion);
                return champion != null && champion.OverlayCount > 0;
            }
            if (desc == Util.GetStringId(Tally, 2) || desc == Util.GetStringId(Tenki, 0)) return true;
            if (desc == Util.GetStringId(Watch, 0)) return Field(Golgonda);
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null)
            {
                if (link.IsActivateCode(GungHo))
                {
                    // A properly summoned Merrymaker is still on the field on
                    // the Fraktall line. There is no Machine in the GY yet.
                    int choice = Field(Merrymaker) && !Grave(Shuraig) ? 1152 : 1190;
                    if (options.Contains(choice)) return options.IndexOf(choice);
                }
                if (link.IsActivateCode(Champion) && options.Contains(Util.GetStringId(Champion, 4)))
                    return options.IndexOf(Util.GetStringId(Champion, 4));
                if (link.IsActivateCode(Hammer) && options.Contains(Util.GetStringId(Hammer, 2)))
                    return options.IndexOf(Util.GetStringId(Hammer, 2));
            }
            return base.OnSelectOption(options);
        }

        private IList<ClientCard> TallyCost(IList<ClientCard> cards, int min, int max)
        {
            // Golgonda cheats Merrymaker out, so it cannot be revived. A
            // normally made Merrymaker carries the two original Level 4s.
            ClientCard champion = Body(Champion);
            if (champion == null) return null;
            bool proper = champion.Overlays.Any(id => id == Fraktall || id == Ratpier || id == SpringKitt);
            int room = 5 - Bot.GetMonstersInMainZone().Count;
            int count = Math.Min(Math.Min(max, room), proper ? 3 : 2);
            count = Math.Min(count, cards.Count(c => c.Controller == 0));
            return Prefer(cards, Math.Max(min, count), max, Rockey, Merrymaker, Fraktall, Ratpier, Brothers, Captain);
        }

        private IList<ClientCard> TriCost(int source, IList<ClientCard> cards, int min, int max, bool cancelable)
        {
            // SelectSubGroup can ask repeatedly for just one card. Once a
            // Link-2 group is finishable, continue only for the Link-4 line.
            bool big = Bot.HasInExtra(Shuraig) && (source == Hammer ? Bot.Graveyard.Count(IsTri) >= 4
                : TriFuel() >= 4 && (Field(Ferrijit) || Field(Champion) || EnemyBoard()));
            if (min == 0 && cancelable && !big) return new List<ClientCard>();
            int count = Math.Max(min, Math.Min(big ? 4 : 2, Math.Min(max, cards.Count)));
            if (big)
                return Prefer(cards, count, max, Tigermortar, Broadbull, Ratpier, Drident, SpringKitt,
                    Nervall, Kitt, Fraktall, Kerass, Bearbrumm, Ferrijit, Shuraig, Hammer);
            return Prefer(cards, count, max, Fraktall, Nervall, Kitt, Ratpier, SpringKitt, Kerass, Hammer);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0) return null;
            if (cards.All(c => c.Location == CardLocation.Overlay))
            {
                if (source == Tally && Duel.GetCurrentSolvingChainInfo() == null) return TallyCost(cards, min, max);
                if (source == Zexal) return Prefer(cards, min, max, Twins, GungHo, Merrymaker, Broadbull);
                if (source == Captain) return Prefer(cards, min, max, Rockey, Brothers, Captain, Merrymaker);
                if (source == Broadbull || source == Drident || source == Tigermortar)
                    return Prefer(cards, min, max, SpringKitt, Ratpier, Drident, Barrage);
                return null;
            }

            switch (source)
            {
                case Tenki:
                    return !Hand(Ratpier) && !Field(Champion) ? Prefer(cards, min, max, Ratpier, Fraktall)
                        : Prefer(cards, min, max, Fraktall, Ratpier);
                case Ratpier:
                    return Prefer(cards, min, max, Barrage);
                case Barrage:
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, Tenki, Barrage);
                    if (hint == HintMsg.Target) return Prefer(cards, min, max, Drident, Tigermortar, Broadbull);
                    return Prefer(cards, min, max, Ratpier);
                case Drident:
                case Tigermortar:
                case Broadbull:
                    if (hint == Util.GetStringId(Tigermortar, 2)) return Prefer(cards, min, max, Broadbull, Drident, Tigermortar);
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, Fraktall, Ratpier);
                    return Prefer(cards, min, max, Ratpier);
                case Golgonda:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Merrymaker, GungHo);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, Booty, Watch, Captain, Brothers, Rockey, SpringKitt, Tally);
                case Booty:
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, Golgonda);
                case Watch:
                    return hint == HintMsg.ToGrave ? Prefer(cards, min, max, Captain, Rockey, Brothers)
                        : Prefer(cards, min, max, Golgonda, Rockey, SpringKitt, Brothers);
                case Merrymaker:
                    return Prefer(cards, min, max, Rockey, Brothers, Captain, SpringKitt);
                case Rockey:
                case Brothers:
                case Captain:
                    if (hint == HintMsg.Target) return Prefer(cards, min, max, Merrymaker, GungHo);
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                    return Prefer(cards, min, max, SpringKitt, Rockey, Golgonda, Brothers, Captain);
                case Champion:
                    if (hint == HintMsg.AddToHand)
                        return Hand(Tally) ? Prefer(cards, min, max, Regulus, SpringKitt, Rockey)
                            : Prefer(cards, min, max, Tally, Regulus, SpringKitt);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, Golgonda);
                case Tally:
                    if (hint == HintMsg.AddToHand)
                        return Hand(SpringKitt) || Grave(SpringKitt) ? Prefer(cards, min, max, Brothers, Rockey, Captain)
                            : Prefer(cards, min, max, SpringKitt, Rockey, Brothers, Captain);
                    if (hint == HintMsg.Target) return Threat(cards, min, max) ?? Prefer(cards, min, max, Champion);
                    return Prefer(cards, min, max, SpringKitt, Rockey, Merrymaker, Brothers, Captain);
                case GungHo:
                    return hint == HintMsg.SpSummon ? Prefer(cards, min, max, Captain)
                        : Prefer(cards, min, max, Regulus, SpringKitt, Rockey, Captain);
                case SpringKitt:
                    return Prefer(cards, min, max, Rockey, Fraktall, GungHo, Merrymaker, Brothers, Kitt);
                case Regulus:
                    return Prefer(cards, min, max, GungHo, Merrymaker, Captain, Brothers, Rockey, Regulus);
                case Zexal:
                    return Threat(cards, min, max);
                case Twins:
                    return Prefer(cards, min, max, GungHo, Broadbull, Merrymaker, Drident, Tigermortar);
                case Fraktall:
                case Nervall:
                case Kerass:
                case Kitt:
                case Hammer:
                    if (hint == HintMsg.Remove) return TriCost(source, cards, min, max, cancelable);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Shuraig, Bearbrumm, Ferrijit);
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, Fraktall, SpringKitt, Kerass, Kitt);
                    return Prefer(cards, min, max, Kitt, Nervall, SpringKitt, Kerass);
                case Ferrijit:
                case Bearbrumm:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, Hammer);
                    if (hint == HintMsg.SpSummon)
                        return Field(Champion) ? Prefer(cards, min, max, SpringKitt, Kerass, Kitt, Fraktall)
                            : Prefer(cards, min, max, Fraktall, Ratpier, Kerass, Kitt, SpringKitt);
                    return Prefer(cards, min, max, Brothers, Golgonda, Kerass, Booty, Tenki, Watch, Barrage,
                        Ratpier, Kitt, Nervall, Captain, Rockey, _CardId.InfiniteImpermanence, _CardId.AshBlossom);
                case Shuraig:
                    if (hint == HintMsg.Remove) return Threat(cards, min, max);
                    return Field(Champion) ? Prefer(cards, min, max, Kerass, SpringKitt, Kitt)
                        : Prefer(cards, min, max, SpringKitt, Fraktall, Kerass);
                case Elf:
                    return Prefer(cards, min, max, Ferrijit, Bearbrumm, Kitt, Kerass);
            }
            return null;
        }
    }
}
