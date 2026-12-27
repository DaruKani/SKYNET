using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Springans", "AI_Springans")]
    public class SpringansExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Ratpier = 78872731; // Zoodiac Ratpier
            public const int Fraktall = 87209160; // Tri-Brigade Fraktall
            public const int Kitt = 56196385; // Tri-Brigade Kitt
            public const int Nervall = 14816857; // Tri-Brigade Nervall
            public const int Kerass = 50810455; // Tri-Brigade Kerass
            public const int SpringKitt = 19304410; // Tri-Brigade Springans Kitt
            public const int Captain = 29601381; // Springans Captain Sargas
            public const int Rockey = 20424878; // Springans Rockey
            public const int Brothers = 67436768; // Springans Brothers
            public const int Regulus = 10604644; // Therion "King" Regulus
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Barrage = 46060017; // Zoodiac Barrage
            public const int Tenki = 57103969; // Fire Formation - Tenki
            public const int Hammer = 92269002; // Tri-Brigade Hammer
            public const int Watch = 23499963; // Springans Watch
            public const int Booty = 7496001; // Springans Booty
            public const int Golgonda = 60884672; // Great Sand Sea - Gold Golgonda
            public const int Tally = 9175957; // Tally-ho! Springans

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Drident = 48905153; // Zoodiac Drident
            public const int Tigermortar = 11510448; // Zoodiac Tigermortar
            public const int Broadbull = 85115440; // Zoodiac Broadbull
            public const int Ferrijit = 26847978; // Tri-Brigade Ferrijit the Barren Blossom
            public const int Bearbrumm = 47163170; // Tri-Brigade Bearbrumm the Rampant Rampager
            public const int Shuraig = 99726621; // Tri-Brigade Shuraig the Ominous Omen
            public const int Elf = 27381364; // Spright Elf
            public const int Merrymaker = 48285768; // Springans Merrymaker
            public const int Champion = 11132674; // Gigantic "Champion" Sargas
            public const int GungHo = 4079728; // Gung-Ho! Springans!
            public const int Twins = 45852939; // Eclipse Twins
            public const int Zexal = 41522092; // Number F0: Utopic Future Zexal
        }

        public SpringansExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Regulus, () => Ready() && Card.Location == CardLocation.MonsterZone && Respond());
            AddExecutor(ExecutorType.Activate, CardId.Zexal, () => Ready() && Respond() && Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Hammer, HammerAmbush);
            AddExecutor(ExecutorType.Activate, CardId.Shuraig, () => Ready() && (Card.Location == CardLocation.Grave
                ? DefaultCheckWhetherBotCanSearch() : EnemyBoard()));
            AddExecutor(ExecutorType.Activate, CardId.Elf, () => Ready() && Duel.Player == 1 && Enemy.GetMonsterCount() > 0);

            // Ratpier confers a separate ignition effect on each Beast-Warrior
            // Xyz host. A native Drident pop must not consume the first Rat.
            AddExecutor(ExecutorType.Activate, CardId.Tenki, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Summon, CardId.Ratpier, () => !Field(CardId.Champion) && !Field(CardId.Ratpier));
            AddExecutor(ExecutorType.Activate, CardId.Ratpier, () => Ready() && Bot.HasInDeck(CardId.Barrage));
            AddExecutor(ExecutorType.Activate, CardId.Barrage, UseBarrage);
            AddExecutor(ExecutorType.SpSummon, CardId.Drident, () => !Field(CardId.Champion) && UseBody(CardId.Ratpier));
            AddExecutor(ExecutorType.Activate, CardId.Drident, ZooEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Broadbull, () => UseBody(CardId.Drident));
            AddExecutor(ExecutorType.Activate, CardId.Broadbull, ZooEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Tigermortar, () => Field(CardId.Broadbull) && Live(CardId.Ratpier) && UseBody(CardId.Ratpier));
            AddExecutor(ExecutorType.Activate, CardId.Tigermortar, ZooEffect);
            AddExecutor(ExecutorType.Activate, CardId.Fraktall, () => Card.Location == CardLocation.Hand && Field(CardId.Broadbull) && TriBrigadeEffect());
            AddExecutor(ExecutorType.SpSummon, CardId.Ferrijit, () => UseBodies(CardId.Broadbull, CardId.Tigermortar));
            AddExecutor(ExecutorType.Activate, CardId.Ferrijit, FerrijitEffect);

            AddExecutor(ExecutorType.Activate, CardId.Merrymaker, MerryEffect);
            AddExecutor(ExecutorType.Activate, CardId.Rockey, SpringMonster);
            AddExecutor(ExecutorType.Activate, CardId.Brothers, SpringMonster);
            AddExecutor(ExecutorType.Activate, CardId.Captain, SpringMonster);
            AddExecutor(ExecutorType.SpSummon, CardId.Champion, () => !Field(CardId.Champion) && UseBody(CardId.Merrymaker));
            AddExecutor(ExecutorType.Activate, CardId.Champion, ChampionEffect);
            AddExecutor(ExecutorType.Activate, CardId.Tally, TallyEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.GungHo, GungHoSummon);
            AddExecutor(ExecutorType.Activate, CardId.GungHo, GungHoEffect);
            AddExecutor(ExecutorType.Activate, CardId.SpringKitt, SpringKittEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Broadbull, () => Field(CardId.GungHo) && !Field(CardId.Merrymaker)
                && !Field(CardId.Bearbrumm) && Pair(4, CardId.SpringKitt, CardId.Rockey));
            AddExecutor(ExecutorType.SpSummon, CardId.Twins, TwinsSummon);
            AddExecutor(ExecutorType.Activate, CardId.Twins, () => Ready() && (Card.Location == CardLocation.Grave
                || Enemy.GetMonsterCount() > 1 && !Field(CardId.GungHo) && !Field(CardId.Merrymaker)));

            AddExecutor(ExecutorType.Activate, CardId.Golgonda, GolgondaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Booty, BootyEffect);
            AddExecutor(ExecutorType.Activate, CardId.Watch, () => Ready() && !Field(CardId.Champion) && DefaultCheckWhetherBotCanSearch());

            AddExecutor(ExecutorType.Activate, CardId.Fraktall, TriBrigadeEffect);
            AddExecutor(ExecutorType.Activate, CardId.Kitt, TriBrigadeEffect);
            AddExecutor(ExecutorType.Activate, CardId.Nervall, TriBrigadeEffect);
            AddExecutor(ExecutorType.Activate, CardId.Kerass, TriBrigadeEffect);
            AddExecutor(ExecutorType.Summon, CardId.Fraktall, () => !Field(CardId.Fraktall) && !Field(CardId.Ferrijit));
            AddExecutor(ExecutorType.SpSummon, CardId.Bearbrumm, () => UseBodies(CardId.Shuraig, CardId.Ferrijit)
                || Field(CardId.Champion) && UseBodies(CardId.Shuraig, CardId.Fraktall));
            AddExecutor(ExecutorType.SpSummon, CardId.Zexal, FutureSummon);
            AddExecutor(ExecutorType.Activate, CardId.Regulus, () => Ready() && Card.Location == CardLocation.Hand
                && !Field(CardId.Regulus) && (!Field(CardId.GungHo) || Field(CardId.Zexal) || !Field(CardId.Merrymaker)));
            AddExecutor(ExecutorType.Activate, CardId.Bearbrumm, BearbrummEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Merrymaker, () => !Field(CardId.Champion)
                && Pair(4, CardId.Fraktall, CardId.Ratpier, CardId.Rockey, CardId.Brothers, CardId.SpringKitt));
            AddExecutor(ExecutorType.SpSummon, CardId.Elf, ElfSummon);

            AddExecutor(ExecutorType.Summon, CardId.Rockey, NormalSpringans);
            AddExecutor(ExecutorType.Summon, CardId.Brothers, NormalSpringans);
            AddExecutor(ExecutorType.Summon, CardId.SpringKitt, NormalSpringans);
            AddExecutor(ExecutorType.Summon, CardId.Kitt, () => TriFuel() >= 2 && !Field(CardId.Elf));
            AddExecutor(ExecutorType.Summon, CardId.Nervall, () => TriFuel() >= 2 && !Field(CardId.Elf));
            AddExecutor(ExecutorType.Summon, CardId.Kerass, () => TriFuel() >= 2 && !Field(CardId.Elf));
            AddExecutor(ExecutorType.SpellSet, CardId.Hammer, () => !Bot.HasInSpellZone(CardId.Hammer));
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
            return Field(CardId.Champion) && (UseBodies(CardId.Rockey, CardId.SpringKitt) || UseBodies(CardId.Brothers, CardId.SpringKitt)
                || UseBodies(CardId.Rockey, CardId.Brothers));
        }

        private bool TwinsSummon()
        {
            if (!Field(CardId.GungHo) || !Field(CardId.Merrymaker) || !Field(CardId.Champion)) return false;
            // Put a Machine in the GY for the hand summon of Regulus.
            return Hand(CardId.Regulus) ? UseBodies(CardId.Rockey, CardId.GungHo) : UseBodies(CardId.Rockey, CardId.Merrymaker);
        }

        private bool FutureSummon()
        {
            if (Field(CardId.Zexal)) return false;
            if (Field(CardId.Champion) && (UseBodies(CardId.Twins, CardId.Merrymaker) || UseBodies(CardId.Twins, CardId.GungHo)
                || UseBodies(CardId.GungHo, CardId.Broadbull) || UseBodies(CardId.GungHo, CardId.Merrymaker))) return true;
            return !Hand(CardId.Fraktall) && !Field(CardId.Ferrijit) && UseBodies(CardId.Broadbull, CardId.Tigermortar);
        }

        private bool ElfSummon()
        {
            if (!Field(CardId.Champion) || !Field(CardId.Bearbrumm) || Hand(CardId.Regulus)) return false;
            return UseBodies(CardId.Bearbrumm, CardId.SpringKitt) || UseBodies(CardId.Bearbrumm, CardId.Kerass) || UseBodies(CardId.Bearbrumm, CardId.Kitt);
        }

        private bool UseBarrage()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Field(CardId.Drident) || Field(CardId.Broadbull) || Field(CardId.Tigermortar);
            return !Field(CardId.Ratpier) && !Field(CardId.Drident) && !Field(CardId.Champion) && !Field(CardId.Broadbull) && Bot.HasInDeck(CardId.Ratpier);
        }

        private bool ZooEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Ratpier, 1)) return Live(CardId.Ratpier);
            if (Card.IsCode(CardId.Tigermortar))
                return Grave(CardId.Ratpier) && Live(CardId.Ratpier) && !Card.Overlays.Contains(CardId.Ratpier) && Field(CardId.Broadbull);
            if (Card.IsCode(CardId.Broadbull)) return DefaultCheckWhetherBotCanSearch();
            if (Card.IsCode(CardId.Drident))
                return (!Card.Overlays.Contains(CardId.Ratpier) || !Live(CardId.Ratpier) || Duel.Player == 1)
                    && (Enemy.GetFaceupMonsters().Count > 0 || Enemy.GetSpells().Any(c => c.IsFaceup()));
            return false;
        }

        private bool GolgondaEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Golgonda) && !Field(CardId.Champion) && !Field(CardId.Ferrijit) && !Field(CardId.Bearbrumm);
            if (AI.SelectingEffectYn && ActivateDescription < 0 || ActivateDescription == Util.GetStringId(CardId.Golgonda, 1)) return Enemy.GetMonsterCount() > 0;
            return !Field(CardId.Champion) && !Field(CardId.Merrymaker) && !Field(CardId.Bearbrumm) && Bot.HasInExtra(CardId.Merrymaker);
        }

        private bool BootyEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Booty, 0) && Card.Location == CardLocation.SpellZone
                && Card.IsFaceup()) return Enemy.GetFaceupMonsters().Count > 0;
            return !Field(CardId.Champion) && !Field(CardId.Golgonda) && !Hand(CardId.Golgonda) && !Field(CardId.Ferrijit) && !Field(CardId.Bearbrumm);
        }

        private bool MerryEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Merrymaker, 1))
                return Duel.Player == 1 && (Util.IsChainTarget(Card) || Enemy.GetMonsterCount() > 0);
            return Bot.HasInDeck(CardId.Rockey, CardId.Brothers, CardId.Captain, CardId.SpringKitt);
        }

        private bool SpringMonster()
        {
            if (!Ready()) return false;
            if (Card.IsCode(CardId.Rockey) && (AI.SelectingEffectYn && ActivateDescription < 0 || ActivateDescription == Util.GetStringId(CardId.Rockey, 0)))
                return Grave(CardId.SpringKitt) || !Field(CardId.Champion) && (Grave(CardId.Golgonda) || Grave(CardId.Brothers) || Grave(CardId.Captain));
            if (Card.IsCode(CardId.Brothers) && (AI.SelectingEffectYn && ActivateDescription < 0 || ActivateDescription == Util.GetStringId(CardId.Brothers, 0)))
                return !Field(CardId.Merrymaker) || Field(CardId.Champion);
            if (Card.IsCode(CardId.Captain) && ActivateDescription == Util.GetStringId(CardId.Captain, 1))
                return Duel.Player == 1 && (Enemy.GetFaceupMonsters().Count > 0 || Enemy.GetSpells().Any(c => c.IsFaceup()));
            if (Card.Location == CardLocation.MonsterZone || Field(CardId.Champion)) return false;
            ClientCard merry = Body(CardId.Merrymaker);
            return merry != null && (Card.IsCode(CardId.Rockey) || merry.OverlayCount == 0
                || Card.IsCode(CardId.Captain) && Card.Location == CardLocation.Grave);
        }

        private bool ChampionEffect()
        {
            if (!Ready()) return false;
            // The detach trigger can arrive as a generic effect question.
            // Accepting it as the ignition search can bounce our freshly summoned Kitt.
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Champion, 2))
                return EnemyBoard() || Duel.Player == 0 && Field(CardId.Golgonda);
            return ActivateDescription == Util.GetStringId(CardId.Champion, 1) && Card.OverlayCount > 0
                && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.Tally, CardId.Regulus, CardId.SpringKitt);
        }

        private bool TallyEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Enemy.GetFaceupMonsters().Any(c => c.OverlayCount > 0) || Field(CardId.Champion) && EnemyBoard();
            if (!DefaultCheckWhetherBotCanSearch() || Duel.GetCurrentChainCard() != null) return false;
            ClientCard champion = Body(CardId.Champion);
            if (champion != null) return champion.OverlayCount > 0 && !Field(CardId.GungHo);
            if (Duel.Player != 0 || Field(CardId.Merrymaker) || Field(CardId.Drident)) return false;
            // Do not spend the shared search/revival on the Fraktall window.
            // Two Level 4s or an available Tri-Brigade line already reach Sargas.
            if (Bot.GetFaceupMonsters().Count(c => c.Level == 4) >= 2 || Field(CardId.Ferrijit)
                || Field(CardId.Fraktall) && (TriFuel() >= 2 || Field(CardId.Bearbrumm))) return false;
            // Golgonda can discard this copy and Sargas can search another.
            if (Card.Location == CardLocation.Hand && Field(CardId.Golgonda)
                && Bot.HasInExtra(CardId.Merrymaker) && Bot.HasInExtra(CardId.Champion)
                && (Searchable(CardId.Tally) || Bot.Hand.Any(c => c != Card && c.IsCode(CardId.Tally)))) return false;
            if (Field(CardId.Golgonda))
                return !Bot.Hand.Any(c => c != Card && c.IsCode(CardId.Watch, CardId.Booty, CardId.Rockey,
                    CardId.Brothers, CardId.Captain, CardId.SpringKitt));
            return !Hand(CardId.SpringKitt) && Bot.GetFaceupMonsters().Any(c => c.Level == 4
                && c.IsCode(CardId.Fraktall, CardId.Rockey, CardId.Brothers));
        }

        private bool GungHoEffect()
        {
            if (!Ready()) return false;
            // Both effects use the same once-per-turn limit. Reserve two
            // materials for the Regulus search instead of fetching Captain.
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.GungHo, 0))
                return Card.Location == CardLocation.Grave || Card.OverlayCount < 2;
            return Card.Location == CardLocation.MonsterZone && Card.OverlayCount >= 2;
        }

        private bool SpringKittEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Field(CardId.GungHo) || !Field(CardId.Merrymaker) && !Field(CardId.Champion);
            if (Card.Location != CardLocation.Hand || Field(CardId.SpringKitt) || Field(CardId.Merrymaker) && !Field(CardId.GungHo)) return false;
            return Field(CardId.GungHo) || Field(CardId.Zexal) || !Field(CardId.Champion) && (Field(CardId.Rockey) || Field(CardId.Brothers)
                || Field(CardId.Fraktall) && !Field(CardId.Bearbrumm) && TriFuel() < 2);
        }

        private bool NormalSpringans()
        {
            return !Field(CardId.Elf) && (Bot.GetFaceupMonsters().Any(c => c.Level == 4)
                || Hand(CardId.SpringKitt) || Card.IsCode(CardId.Rockey) && Grave(CardId.SpringKitt) || Bot.GetMonsterCount() == 0);
        }

        private static bool IsTri(ClientCard c)
        {
            return c.IsCode(CardId.Fraktall, CardId.Kitt, CardId.Nervall, CardId.Kerass, CardId.SpringKitt, CardId.Hammer, CardId.Ferrijit, CardId.Shuraig, CardId.Bearbrumm);
        }

        private int TriFuel()
        {
            return Bot.Graveyard.Count(c => c.IsCode(CardId.Ratpier, CardId.Broadbull, CardId.Drident, CardId.Tigermortar)
                || IsTri(c) && !c.IsCode(CardId.Hammer));
        }

        private bool TriBrigadeEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave)
                return Card.IsCode(CardId.Kitt) ? Bot.HasInDeck(CardId.Nervall, CardId.SpringKitt) : DefaultCheckWhetherBotCanSearch();
            if (Card.Location == CardLocation.Hand)
            {
                if (Card.IsCode(CardId.Kerass)) return !Field(CardId.Elf) && !Field(CardId.Bearbrumm) && !Field(CardId.Fraktall) && TriFuel() > 0;
                return Card.IsCode(CardId.Fraktall) && Bot.HasInDeck(CardId.Kitt, CardId.Nervall) && !Field(CardId.Bearbrumm);
            }
            if (Card.IsCode(CardId.Fraktall) && ActivateDescription != Util.GetStringId(CardId.Fraktall, 1)) return false;
            return TriFuel() >= 2 && !Field(CardId.Bearbrumm) && !Field(CardId.Shuraig) && !Field(CardId.Elf);
        }

        private bool FerrijitEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Bot.Deck.Count > 1 && DefaultCheckWhetherBotCanDraw();
            return !Field(CardId.Fraktall) && (Hand(CardId.Fraktall) || Hand(CardId.Kerass) || Hand(CardId.SpringKitt) || Hand(CardId.Kitt));
        }

        private bool BearbrummEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Searchable(CardId.Hammer) && Bot.Hand.Count > 0 && !Hand(CardId.Hammer);
            if (Bot.Hand.Count < 2 || Field(CardId.SpringKitt) || Field(CardId.Elf)) return false;
            if (Field(CardId.Champion)) return Field(CardId.Zexal) && Bot.Banished.Any(c => c.IsCode(CardId.SpringKitt, CardId.Kerass, CardId.Kitt));
            return Field(CardId.Fraktall) && !Field(CardId.Ratpier) && Bot.Banished.Any(c => c.IsCode(CardId.Fraktall, CardId.Ratpier));
        }

        private bool HammerAmbush()
        {
            if (!Ready() || Duel.Player != 1 || !EnemyBoard()) return false;
            // Shuraig triggers after the chain. Save Hammer if Regulus already
            // answered the only opposing cards and they will leave the field.
            if (Enemy.GetMonsterCount() == 0 && !Util.IsChainTarget(Card)
                && Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Regulus))
                && Enemy.GetSpells().All(c => c.IsFaceup() && Duel.CurrentChain.Contains(c)
                    && !c.HasType(CardType.Continuous | CardType.Field | CardType.Equip | CardType.Pendulum))) return false;
            int fuel = Bot.Graveyard.Count(IsTri);
            // Standard demands the exact Link Rating, four for Shuraig.
            return fuel >= 4 && Bot.HasInExtra(CardId.Shuraig)
                || fuel >= 2 && (Util.IsChainTarget(Card) || Duel.Phase == DuelPhase.End);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                if (cardId == CardId.Elf || cardId == CardId.Ferrijit || cardId == CardId.Bearbrumm || cardId == CardId.Shuraig)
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
            if (desc == Util.GetStringId(CardId.Tally, 1))
            {
                ClientCard champion = Body(CardId.Champion);
                return champion != null && champion.OverlayCount > 0;
            }
            if (desc == Util.GetStringId(CardId.Tally, 2) || desc == Util.GetStringId(CardId.Tenki, 0)) return true;
            if (desc == Util.GetStringId(CardId.Watch, 0)) return Field(CardId.Golgonda);
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null)
            {
                if (link.IsActivateCode(CardId.GungHo))
                {
                    // A properly summoned Merrymaker is still on the field on
                    // the Fraktall line. There is no Machine in the GY yet.
                    int choice = Field(CardId.Merrymaker) && !Grave(CardId.Shuraig) ? 1152 : 1190;
                    if (options.Contains(choice)) return options.IndexOf(choice);
                }
                if (link.IsActivateCode(CardId.Champion) && options.Contains(Util.GetStringId(CardId.Champion, 4)))
                    return options.IndexOf(Util.GetStringId(CardId.Champion, 4));
                if (link.IsActivateCode(CardId.Hammer) && options.Contains(Util.GetStringId(CardId.Hammer, 2)))
                    return options.IndexOf(Util.GetStringId(CardId.Hammer, 2));
            }
            return base.OnSelectOption(options);
        }

        private IList<ClientCard> TallyCost(IList<ClientCard> cards, int min, int max)
        {
            // Golgonda cheats Merrymaker out, so it cannot be revived. A
            // normally made Merrymaker carries the two original Level 4s.
            ClientCard champion = Body(CardId.Champion);
            if (champion == null) return null;
            bool proper = champion.Overlays.Any(id => id == CardId.Fraktall || id == CardId.Ratpier || id == CardId.SpringKitt);
            int room = 5 - Bot.GetMonstersInMainZone().Count;
            int count = Math.Min(Math.Min(max, room), proper ? 3 : 2);
            count = Math.Min(count, cards.Count(c => c.Controller == 0));
            return Prefer(cards, Math.Max(min, count), max, CardId.Rockey, CardId.Merrymaker, CardId.Fraktall, CardId.Ratpier, CardId.Brothers, CardId.Captain);
        }

        private IList<ClientCard> TriCost(int source, IList<ClientCard> cards, int min, int max, bool cancelable)
        {
            // SelectSubGroup can ask repeatedly for just one card. Once a
            // Link-2 group is finishable, continue only for the Link-4 line.
            bool big = Bot.HasInExtra(CardId.Shuraig) && (source == CardId.Hammer ? Bot.Graveyard.Count(IsTri) >= 4
                : TriFuel() >= 4 && (Field(CardId.Ferrijit) || Field(CardId.Champion) || EnemyBoard()));
            if (min == 0 && cancelable && !big) return new List<ClientCard>();
            int count = Math.Max(min, Math.Min(big ? 4 : 2, Math.Min(max, cards.Count)));
            if (big)
                return Prefer(cards, count, max, CardId.Tigermortar, CardId.Broadbull, CardId.Ratpier, CardId.Drident, CardId.SpringKitt,
                    CardId.Nervall, CardId.Kitt, CardId.Fraktall, CardId.Kerass, CardId.Bearbrumm, CardId.Ferrijit, CardId.Shuraig, CardId.Hammer);
            return Prefer(cards, count, max, CardId.Fraktall, CardId.Nervall, CardId.Kitt, CardId.Ratpier, CardId.SpringKitt, CardId.Kerass, CardId.Hammer);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0) return null;
            if (cards.All(c => c.Location == CardLocation.Overlay))
            {
                if (source == CardId.Tally && Duel.GetCurrentSolvingChainInfo() == null) return TallyCost(cards, min, max);
                if (source == CardId.Zexal) return Prefer(cards, min, max, CardId.Twins, CardId.GungHo, CardId.Merrymaker, CardId.Broadbull);
                if (source == CardId.Captain) return Prefer(cards, min, max, CardId.Rockey, CardId.Brothers, CardId.Captain, CardId.Merrymaker);
                if (source == CardId.Broadbull || source == CardId.Drident || source == CardId.Tigermortar)
                    return Prefer(cards, min, max, CardId.SpringKitt, CardId.Ratpier, CardId.Drident, CardId.Barrage);
                return null;
            }

            switch (source)
            {
                case CardId.Tenki:
                    return !Hand(CardId.Ratpier) && !Field(CardId.Champion) ? Prefer(cards, min, max, CardId.Ratpier, CardId.Fraktall)
                        : Prefer(cards, min, max, CardId.Fraktall, CardId.Ratpier);
                case CardId.Ratpier:
                    return Prefer(cards, min, max, CardId.Barrage);
                case CardId.Barrage:
                    if (hint == HintMsg.Destroy) return Prefer(cards, min, max, CardId.Tenki, CardId.Barrage);
                    if (hint == HintMsg.Target) return Prefer(cards, min, max, CardId.Drident, CardId.Tigermortar, CardId.Broadbull);
                    return Prefer(cards, min, max, CardId.Ratpier);
                case CardId.Drident:
                case CardId.Tigermortar:
                case CardId.Broadbull:
                    if (hint == Util.GetStringId(CardId.Tigermortar, 2)) return Prefer(cards, min, max, CardId.Broadbull, CardId.Drident, CardId.Tigermortar);
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Fraktall, CardId.Ratpier);
                    return Prefer(cards, min, max, CardId.Ratpier);
                case CardId.Golgonda:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Merrymaker, CardId.GungHo);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Booty, CardId.Watch, CardId.Captain, CardId.Brothers, CardId.Rockey, CardId.SpringKitt, CardId.Tally);
                case CardId.Booty:
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Golgonda);
                case CardId.Watch:
                    return hint == HintMsg.ToGrave ? Prefer(cards, min, max, CardId.Captain, CardId.Rockey, CardId.Brothers)
                        : Prefer(cards, min, max, CardId.Golgonda, CardId.Rockey, CardId.SpringKitt, CardId.Brothers);
                case CardId.Merrymaker:
                    return Prefer(cards, min, max, CardId.Rockey, CardId.Brothers, CardId.Captain, CardId.SpringKitt);
                case CardId.Rockey:
                case CardId.Brothers:
                case CardId.Captain:
                    if (hint == HintMsg.Target) return Prefer(cards, min, max, CardId.Merrymaker, CardId.GungHo);
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                    return Prefer(cards, min, max, CardId.SpringKitt, CardId.Rockey, CardId.Golgonda, CardId.Brothers, CardId.Captain);
                case CardId.Champion:
                    if (hint == HintMsg.AddToHand)
                        return Hand(CardId.Tally) ? Prefer(cards, min, max, CardId.Regulus, CardId.SpringKitt, CardId.Rockey)
                            : Prefer(cards, min, max, CardId.Tally, CardId.Regulus, CardId.SpringKitt);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Golgonda);
                case CardId.Tally:
                    // Duplicate copies of Kitt must not crowd out Merrymaker.
                    // Keep the Rank 4 and both different bodies for Gung-Ho.
                    if (min >= 2 && cards.All(c => c.Location == CardLocation.Hand || c.Location == CardLocation.Grave))
                    {
                        var distinct = cards.Where(c => c.Controller == 0).GroupBy(c => c.CurrentCode)
                            .Select(g => g.OrderBy(c => c.Location == CardLocation.Grave ? 0 : 1).First()).ToList();
                        var group = Prefer(distinct, min, max, CardId.SpringKitt, CardId.Rockey, CardId.Merrymaker, CardId.Brothers);
                        if (group != null) return group;
                    }
                    if (hint == HintMsg.AddToHand)
                        return Hand(CardId.SpringKitt) || Grave(CardId.SpringKitt) ? Prefer(cards, min, max, CardId.Brothers, CardId.Rockey, CardId.Captain)
                            : Prefer(cards, min, max, CardId.SpringKitt, CardId.Rockey, CardId.Brothers, CardId.Captain);
                    if (hint == HintMsg.Target) return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Champion);
                    return Prefer(cards, min, max, CardId.SpringKitt, CardId.Rockey, CardId.Merrymaker, CardId.Brothers, CardId.Captain);
                case CardId.GungHo:
                    return hint == HintMsg.SpSummon ? Prefer(cards, min, max, CardId.Captain)
                        : Prefer(cards, min, max, CardId.Regulus, CardId.SpringKitt, CardId.Rockey, CardId.Captain);
                case CardId.SpringKitt:
                    return Prefer(cards, min, max, CardId.Rockey, CardId.Fraktall, CardId.GungHo, CardId.Merrymaker, CardId.Brothers, CardId.Kitt);
                case CardId.Regulus:
                    return Prefer(cards, min, max, CardId.GungHo, CardId.Merrymaker, CardId.Captain, CardId.Brothers, CardId.Rockey, CardId.Regulus);
                case CardId.Zexal:
                    return Threat(cards, min, max);
                case CardId.Twins:
                    return Prefer(cards, min, max, CardId.GungHo, CardId.Broadbull, CardId.Merrymaker, CardId.Drident, CardId.Tigermortar);
                case CardId.Fraktall:
                case CardId.Nervall:
                case CardId.Kerass:
                case CardId.Kitt:
                case CardId.Hammer:
                    if (hint == HintMsg.Remove) return TriCost(source, cards, min, max, cancelable);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Shuraig, CardId.Bearbrumm, CardId.Ferrijit);
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Fraktall, CardId.SpringKitt, CardId.Kerass, CardId.Kitt);
                    return Prefer(cards, min, max, CardId.Kitt, CardId.Nervall, CardId.SpringKitt, CardId.Kerass);
                case CardId.Ferrijit:
                case CardId.Bearbrumm:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Hammer);
                    if (hint == HintMsg.SpSummon)
                        return Field(CardId.Champion) ? Prefer(cards, min, max, CardId.SpringKitt, CardId.Kerass, CardId.Kitt, CardId.Fraktall)
                            : Prefer(cards, min, max, CardId.Fraktall, CardId.Ratpier, CardId.Kerass, CardId.Kitt, CardId.SpringKitt);
                    return Prefer(cards, min, max, CardId.Brothers, CardId.Golgonda, CardId.Kerass, CardId.Booty, CardId.Tenki, CardId.Watch, CardId.Barrage,
                        CardId.Ratpier, CardId.Kitt, CardId.Nervall, CardId.Captain, CardId.Rockey, _CardId.InfiniteImpermanence, _CardId.AshBlossom);
                case CardId.Shuraig:
                    if (hint == HintMsg.Remove) return Threat(cards, min, max);
                    return Field(CardId.Champion) ? Prefer(cards, min, max, CardId.Kerass, CardId.SpringKitt, CardId.Kitt)
                        : Prefer(cards, min, max, CardId.SpringKitt, CardId.Fraktall, CardId.Kerass);
                case CardId.Elf:
                    return Prefer(cards, min, max, CardId.Ferrijit, CardId.Bearbrumm, CardId.Kitt, CardId.Kerass);
            }
            return null;
        }
    }
}
