using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using WindBot.Game.AI.Enums;
using YGOSharp.OCGWrapper.Enums;
using static WindBot.Game.AI.Decks.FireKingExecutor.CardId;

namespace WindBot.Game.AI.Decks
{
    [Deck("FireKing", "AI_FireKing")]
    public class FireKingExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Ponix = 90681088; // Legendary Fire King Ponix
            public const int Ulcanix = 44455560; // Fire King Courtier Ulcanix
            public const int Sacred = 66431519; // Sacred Fire King Garunix
            public const int HighGarunix = 23015896; // Fire King High Avatar Garunix
            public const int Kirin = 2526224; // Fire King High Avatar Kirin
            public const int Arvata = 18621798; // Fire King Avatar Arvata
            public const int Rangbali = 38910263; // Fire King Avatar Rangbali
            public const int Barong = 69000994; // Fire King Avatar Barong
            public const int Poplar = 90241276; // Snake-Eyes Poplar
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int Sanctuary = 65305978; // Fire King Sanctuary
            public const int Island = 57554544; // Fire King Island
            public const int SkyBurn = 91703676; // Fire King Sky Burn
            public const int Original = 89023486; // Original Sinful Spoils - Snake-Eye
            public const int Circle = 59388357; // Circle of the Fire Kings
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int OneForOne = 2295440; // One for One
            public const int Onslaught = 22993208; // Onslaught of the Fire Kings

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Eternity = 64182380; // Garunix Eternity, Hyang of the Fire Kings
            public const int Wolf = 87871125; // Salamangreat Sunlight Wolf
            public const int Heatsoul = 61245672; // Decode Talker Heatsoul
            public const int Linkuriboh = 41999284; // Linkuriboh
            public const int Princess = 2772337; // Promethean Princess, Bestower of Flames
            public const int Amblowhale = 20665527; // Amphibious Swarmship Amblowhale
        }

        // A use includes a negated activation. Never infer that its search, destruction
        // or Special Summon succeeded. Those facts come from the next observed position.
        private bool _ponixSearch, _ulcanixSearch, _ulcanixRecruit, _kirinRevive, _arvataRevive;
        private bool _protectIsland, _burnSelectedOwn;
        private bool _originalUsed, _sacredSummon;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private ClientCard _paymentSpell;
        private int _paymentId;

        public FireKingExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            if (ai.Game != null && ai.Game.Connection != null)
                ai.Game.Connection.Disconnected += Disconnect;
            AddExecutor(ExecutorType.Activate, Arvata, ArvataEffect);
            AddExecutor(ExecutorType.Activate, Rangbali, RangbaliEffect);
            AddExecutor(ExecutorType.Activate, Sanctuary, SanctuaryEffect);
            AddExecutor(ExecutorType.Activate, Eternity, EternityEffect);
            AddExecutor(ExecutorType.Activate, Amblowhale, AmblowhaleEffect);
            AddExecutor(ExecutorType.Activate, Wolf, () => Ready() && (Grave(Ponix) || Grave(Kirin)));
            AddExecutor(ExecutorType.Activate, Heatsoul, () => Ready() && Bot.LifePoints > 3000 && Bot.Deck.Count > 1);
            AddExecutor(ExecutorType.Activate, Princess, PrincessEffect);
            AddExecutor(ExecutorType.Activate, Linkuriboh, LinkuribohEffect);
            AddExecutor(ExecutorType.Activate, HighGarunix, () => Card.Location == CardLocation.Grave || Ready());
            AddExecutor(ExecutorType.Activate, Ulcanix, UlcanixEffect);
            // Competing hand triggers after Ulcanix: find the field spell first.
            AddExecutor(ExecutorType.Activate, Ponix, () => Card.Location == CardLocation.Hand && Duel.Player == 0
                && !_ponixSearch && !Field(Sanctuary) && !Hand(Sanctuary) && Searchable(Sanctuary) && Ready());
            AddExecutor(ExecutorType.Activate, Sacred, SacredEffect);
            AddExecutor(ExecutorType.Activate, Ponix, PonixEffect);
            AddExecutor(ExecutorType.Activate, Barong, () => Card.Location == CardLocation.Grave || Ready());
            AddExecutor(ExecutorType.Activate, Onslaught, () => Ready() && Enemy.GetMonsterCount() > 0);
            AddExecutor(ExecutorType.Summon, Ponix, () => !_ponixSearch && Ready());
            AddExecutor(ExecutorType.Summon, Ulcanix, () => !_ulcanixSearch && Ready() && HasOtherFire());
            AddExecutor(ExecutorType.Activate, Poplar, PoplarEffect);
            AddExecutor(ExecutorType.Activate, Original, OriginalEffect);
            AddExecutor(ExecutorType.Summon, Poplar, () => Ready() && !_ponixSearch
                && Live(Ponix) && (Hand(Original) || Searchable(Original)));
            AddExecutor(ExecutorType.Activate, OneForOne, OneForOneEffect);
            AddExecutor(ExecutorType.Activate, Island, IslandEffect);
            AddExecutor(ExecutorType.Activate, Kirin, KirinEffect);
            AddExecutor(ExecutorType.Activate, Circle, CircleEffect);
            AddExecutor(ExecutorType.Activate, SkyBurn, SkyBurnEffect);
            AddExecutor(ExecutorType.SpSummon, Eternity, SummonEternity);
            AddExecutor(ExecutorType.SpSummon, Wolf, SummonWolf);
            AddExecutor(ExecutorType.SpSummon, Linkuriboh, SummonLinkuriboh);
            AddExecutor(ExecutorType.SpSummon, Princess, SummonPrincess);
            AddExecutor(ExecutorType.SpSummon, Heatsoul, () => Field(Princess) && Link(3, Wolf, Linkuriboh));
            AddExecutor(ExecutorType.SpSummon, Amblowhale, SummonAmblowhale);
            AddExecutor(ExecutorType.Summon, Arvata);
            AddExecutor(ExecutorType.Summon, Rangbali);
            AddExecutor(ExecutorType.Summon, Barong);
            AddExecutor(ExecutorType.Summon, Ulcanix, () => Bot.GetMonsterCount() == 0);
            AddExecutor(ExecutorType.Activate, OneForOne, AccessPonix);
            AddExecutor(ExecutorType.Activate, Original, AccessPonix);
            AddExecutor(ExecutorType.Summon, AshBlossomJoyousSpring, AccessPonix);
            FinishRoutes();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card != _paymentSpell) _paymentSpell = null;
            if (player != 0 || card == null)
                return;
            _originalUsed |= card.IsCode(Original);
            _sacredSummon |= card.IsCode(Sacred) && (card.Location == CardLocation.Hand || card.Location == CardLocation.Grave);
            if (card.Location == CardLocation.MonsterZone)
            {
                _ponixSearch |= card.IsCode(Ponix);
                _ulcanixSearch |= card.IsCode(Ulcanix);
            }
            if (card.Location == CardLocation.Grave)
            {
                _ulcanixRecruit |= card.IsCode(Ulcanix);
                _arvataRevive |= card.IsCode(Arvata);
                _kirinRevive |= card.IsCode(Kirin);
            }
        }

        private void Disconnect(Exception error)
        {
            _lifetime.Cancel();
            _paymentSpell = null;
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            _paymentSpell = null;
        }

        public override void OnChainEnd()
        {
            _paymentSpell = null;
            _protectIsland = _burnSelectedOwn = false;
            base.OnChainEnd();
        }

        public override void OnNewTurn()
        {
            _paymentSpell = null;
            _originalUsed = _sacredSummon = false;
            _ponixSearch = _ulcanixSearch = _ulcanixRecruit = _kirinRevive = _arvataRevive = false;
            _protectIsland = _burnSelectedOwn = false;
            base.OnNewTurn();
        }

        // Re-evaluate the best endpoint after each offer. No work queue or cached
        // future moves. The link branch requires three bodies and a live revival.
        private enum Route { HoldPair, BarongSearch, PrincessSearch, PrincessNegate, Draw, BreakBoard }

        private Route Plan()
        {
            bool pressure = enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
                || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos);
            bool recruit = !_ulcanixRecruit && Bot.HasInDeck(HighGarunix);
            bool links = Duel.Player == 0 && !pressure && !EnemyBoard() && Field(Ponix)
                && Field(Sanctuary) && Bot.HasInExtra(Wolf) && Bot.HasInExtra(Linkuriboh)
                && Bot.HasInExtra(Princess) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster);
            if (Enemy.GetMonsterCount() > 0)
                return Route.BreakBoard;
            if (links && _ulcanixSearch && Bot.HasInExtra(Amblowhale) && (Field(HighGarunix) || recruit))
            {
                if (!_kirinRevive && !Hand(Kirin) && Bot.HasInDeck(Kirin) && Bot.HasInExtra(Heatsoul)
                    && (Grave(Arvata) || Hand(Arvata) || !Bot.HasInDeck(Arvata)))
                    return Route.Draw;
                if (!_arvataRevive && Bot.HasInDeck(Arvata))
                    return Route.PrincessNegate;
            }
            if (links && !_ulcanixSearch && (recruit || Field(HighGarunix))
                && DefaultCheckWhetherBotCanSearch() && Live(Kirin))
                return Route.PrincessSearch;
            if (Field(Ponix) && (pressure || !recruit) && !Field(HighGarunix) && !Hand(Kirin))
                return Route.BarongSearch;
            return Route.HoldPair;
        }

        private static bool Fire(ClientCard card)
        {
            return card != null && card.IsMonster() && (card.HasAttribute(CardAttribute.Fire)
                || (card.Attribute == 0 && card.Data?.Attribute == (int)CardAttribute.Fire));
        }

        private IEnumerable<ClientCard> FireResources()
        {
            return Bot.Hand.Concat(Bot.GetFaceupMonsters()).Where(Fire);
        }

        private bool HasOtherFire()
        {
            return FireResources().Any(c => c != Card);
        }

        private bool EvasiveTarget(ClientCard c)
        {
            return Respond() && c.Location == CardLocation.MonsterZone && Util.IsChainTargetOnly(c);
        }

        private int KingsAtEight()
        {
            return Bot.GetFaceupMonsters().Count(c => c.Level == 8 && c.HasSetcode(0x81));
        }

        private bool PonixEffect()
        {
            if (Card.Location == CardLocation.Grave)
                return true;
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
            {
                // Leave the last Main Monster Zone for Kirin to revive High Garunix.
                if (Duel.Player == 1 && Field(Sanctuary) && Field(Sacred) && Grave(HighGarunix)
                    && Grave(Kirin) && Bot.MonsterZone.Take(5).Count(c => c == null) <= 1)
                    return false;
                return !_ponixSearch || !Field(Ponix);
            }
            return DefaultCheckWhetherBotCanSearch();
        }

        private bool UlcanixEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Bot.HasInDeck(HighGarunix);
            return DefaultCheckWhetherBotCanSearch() && HasOtherFire();
        }

        private bool OneForOneEffect()
        {
            // Sending Sacred as cost puts it in the GY before Island's destruction event.
            return Ready() && !_ponixSearch && !Field(Ponix) && Live(Ponix)
                && DefaultCheckWhetherBotCanSearch();
        }

        // Search only the last routes to Ponix after the normal engine actions have
        // declined. A predicted spell after a Normal Summon is never queued.
        private enum Entry { Hold, NormalAsh, SendFieldAsh, SendSacred, SendHandAsh }

        private struct Access
        {
            public int Ash, SacredHand;
            public bool Normal, FieldAsh, Original, One, GraveOpen, SacredGrave;
            public bool PonixOut, Search, Danger;
        }

        private struct Choice
        {
            public Entry First;
            public int Value, Nodes;
        }

        // At most a Normal Summon, payment and summon. A stop competes at every
        // position. Count a search as a prospect, never as a card already drawn.
        private static void Explore(Access p, Entry first, int spent, int depth, long until,
            CancellationToken cancellation, ref Choice best)
        {
            if (best.Nodes >= 12 || depth > 2 || cancellation.IsCancellationRequested || Stopwatch.GetTimestamp() >= until)
                return;
            best.Nodes++;
            bool floatReady = p.SacredHand > 0 || (p.GraveOpen && p.SacredGrave);
            int value = -spent;
            if (p.PonixOut && p.Search) value += 4;
            if (p.PonixOut && p.Danger && floatReady) value += 5;
            if (value > best.Value)
            {
                best.First = first;
                best.Value = value;
            }
            if (p.PonixOut || depth == 2) return;

            if (p.Normal && p.Ash > 1)
            {
                Access next = p;
                next.Normal = false;
                next.FieldAsh = true;
                next.Ash--;
                Explore(next, Entry.NormalAsh, spent + 1, depth + 1, until, cancellation, ref best);
            }
            if (p.Original && p.FieldAsh && p.Ash > 0)
            {
                Access next = p;
                next.Original = next.FieldAsh = false;
                next.PonixOut = true;
                Explore(next, first == Entry.Hold ? Entry.SendFieldAsh : first, spent + 2, depth + 1,
                    until, cancellation, ref best);
            }
            if (!p.One) return;
            Access paid = p;
            paid.One = false;
            paid.PonixOut = true;
            if (p.SacredHand > 0)
            {
                Access next = paid;
                next.SacredHand--;
                next.SacredGrave = true;
                Explore(next, Entry.SendSacred, spent + 2, depth + 1, until, cancellation, ref best);
            }
            if (p.Ash > 1)
            {
                paid.Ash--;
                Explore(paid, Entry.SendHandAsh, spent + 2, depth + 1, until, cancellation, ref best);
            }
        }

        private bool ActiveSpell(int id)
        {
            return Bot.HasInSpellZone(id, true, true) || Enemy.HasInSpellZone(id, true, true);
        }

        private bool AccessPonix()
        {
            long until = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 25;
            MainPhase menu = Duel.MainPhase;
            if (menu == null || Duel.Player != 0 || Duel.CurrentChain.Count != 0 || AI.SelectingEffectYn ||
                (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) ||
                _lifetime.IsCancellationRequested || !Bot.HasInDeck(Ponix) || Card == null || Card.Controller != 0)
                return false;

            bool normal = Type == ExecutorType.Summon;
            bool one = Card.IsCode(OneForOne);
            if (normal)
            {
                if (Card.Location != CardLocation.Hand || !menu.SummonableCards.Contains(Card) ||
                    !Hand(Original) || menu.SummonableCards.Any(c => c.IsCode(Ponix, Ulcanix, Poplar))) return false;
            }
            else if (Type != ExecutorType.Activate || !menu.ActivableCards.Contains(Card) ||
                (Card.Location != CardLocation.Hand && (Card.Location != CardLocation.SpellZone || !Card.IsFacedown())) ||
                (ActivateDescription != -1 && ActivateDescription != 0 && ActivateDescription != Util.GetStringId(Card.Id, 0)))
                return false;
            int bodies = Bot.GetMonsterCount();
            if ((normal || one) ? bodies != 0 : bodies != 1 || !Bot.HasInMonstersZone(AshBlossomJoyousSpring, faceUp: true))
                return false;

            ClientCard spell = normal ? Bot.Hand.First(c => c.IsCode(Original)) : Card;
            if (DefaultSpellWillBeNegated(spell) || DefaultCheckWhetherSpellActivateWillBeNegated(spell) ||
                (spell.Location == CardLocation.Hand && DefaultSpellMustSetFirst()) ||
                DefaultCheckWhetherBotWillBeBanished(CardType.Monster, one ? CardLocation.Hand : CardLocation.MonsterZone) ||
                ActiveSpell(_CardId.DeckLockdown) || ActiveSpell((int)Floodgate.VanitysEmptiness) ||
                enemyResolvedEffectIdList.Contains(_CardId.MaxxC) || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos))
                return false;
            var live = Enemy.GetFaceupMonsters().Where(c => !c.IsDisabled()).ToList();
            if (live.Any(c => c.IsCode((int)Floodgate.FossilDynaPachycephalo, (int)Floodgate.VanitysFiend,
                (int)Floodgate.VanitysRuler, (int)Floodgate.SpellCanceller, (int)Floodgate.BarrierStatueoftheDrought,
                (int)Floodgate.BarrierStatueoftheHeavens, (int)Floodgate.BarrierStatueoftheStormwinds,
                (int)Floodgate.BarrierStatueoftheAbyss, (int)Floodgate.BarrierStatueoftheTorrent))) return false;

            var p = new Access
            {
                Normal = normal, FieldAsh = bodies == 1, One = one, Original = !one,
                Ash = Bot.Hand.Count(c => c.IsCode(AshBlossomJoyousSpring)),
                SacredHand = Bot.Hand.Count(c => c.IsCode(Sacred)),
                SacredGrave = Grave(Sacred),
                GraveOpen = !ActiveSpell((int)Floodgate.Necrovalley) && !ActiveSpell((int)Floodgate.SoulDrain)
            };
            if (one)
            {
                if (_sacredSummon || DefaultCheckWhetherCardIdIsNegated(Sacred) || Bot.LifePoints <= 0 ||
                    (Bot.LifePoints <= 1200 && live.Any(c => c.IsCode((int)Floodgate.SwordsoulSinisterSovereign_QixingLongyuan))))
                    return false;
                p.Danger = Enemy.GetFaceupMonsters().Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints;
            }
            else
            {
                if (_ponixSearch || _originalUsed || ActiveSpell(_CardId.SkillDrain) || DefaultCheckWhetherNumber41IsActive() ||
                    DefaultCheckWhetherCardIdIsNegated(Ponix) || (normal && (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia)
                    || ActiveSpell((int)Floodgate.SecretVillageoftheSpellcasters)))) return false;
                p.Search = DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(Sanctuary, Island, SkyBurn, Circle, Onslaught);
            }

            var best = new Choice();
            Explore(p, Entry.Hold, 0, 0, until, _lifetime.Token, ref best);
            if (_lifetime.IsCancellationRequested || Stopwatch.GetTimestamp() >= until || !ReferenceEquals(menu, Duel.MainPhase))
                return false;
            if (normal) return best.First == Entry.NormalAsh;
            if (one && (best.First == Entry.SendSacred || best.First == Entry.SendHandAsh))
                return AcceptPayment(best.First == Entry.SendSacred ? Sacred : AshBlossomJoyousSpring);
            return !one && best.First == Entry.SendFieldAsh && AcceptPayment(AshBlossomJoyousSpring);
        }

        private bool AcceptPayment(int id)
        {
            _paymentSpell = Card;
            _paymentId = id;
            return true;
        }

        private bool PoplarEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Hand(Original) && !Bot.HasInSpellZone(Poplar, faceUp: true);
            return Card.Location == CardLocation.Hand || Searchable(Original);
        }

        private bool OriginalEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Grave(Poplar) && Searchable(Ponix);
            // Wait for Linkuriboh and Poplar's return as a Continuous Spell.
            // Sending Island here would trigger a friendly board wipe.
            return !_ponixSearch && Live(Ponix) && Bot.HasInSpellZone(Poplar, faceUp: true);
        }

        private bool SanctuaryEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == 96)
            {
                // A replacement may be offered while an opponent's effect resolves.
                if (!Field(Island) || !FireResources().Any())
                    return false;
                _protectIsland = true;
                return true;
            }
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(Sanctuary);
            return Enemy.GetMonsterCount() > 0 && KingsAtEight() >= 2 && Bot.HasInExtra(Eternity);
        }

        private bool IslandEffect()
        {
            if (Card.Location == CardLocation.Grave || Card.Location == CardLocation.Removed)
                return true;
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(Island);
            if (Hand(Original) && Bot.HasInMonstersZone(Poplar, faceUp: true) && !_ponixSearch
                && Bot.HasInExtra(Linkuriboh) && Live(Ponix))
                return false;
            bool deploy = Bot.GetMonsterCount() == 0 && (Hand(Sacred) || Hand(HighGarunix))
                && (!DefaultCheckWhetherBotCanSearch() || !FireResources().Any(c => !c.IsCode(Sacred, HighGarunix)));
            if (ActivateDescription == Util.GetStringId(Island, 1))
                return deploy || (!DefaultCheckWhetherBotCanSearch() && Hand(Ulcanix));
            if (deploy)
                return false;
            if (ActivateDescription != Util.GetStringId(Island, 0) || !DefaultCheckWhetherBotCanSearch())
                return false;
            return FireResources().Any(c => c.Location == CardLocation.Hand
                || c.IsCode(Ponix, Ulcanix, Kirin, Barong, Arvata) || c.IsDisabled());
        }

        private bool SacredEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location != CardLocation.MonsterZone)
                return true;
            // Do not sacrifice a live field monster just for a temporary ATK boost.
            return Bot.HasInDeck(Ulcanix, Kirin, Arvata, Barong, Ponix, HighGarunix, Rangbali)
                || FireResources().Any(c => c != Card && c.IsCode(Ulcanix, Barong, Ponix, Kirin));
        }

        private bool KirinEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return true;
            if (Card.Location != CardLocation.Hand || !HasOtherFire())
                return false;
            if (Bot.GetFaceupMonsters().Any(EvasiveTarget))
                return true;
            if (Duel.LastChainPlayer == 0 || KingsAtEight() >= 2)
                return false;
            bool fuel = FireResources().Any(c => c != Card && c.IsCode(Ponix, Ulcanix, Barong, Kirin, Arvata, Amblowhale));
            if (Duel.Player == 1)
                return fuel && (Field(Sanctuary) || Grave(Sacred) || Hand(Sacred) || EnemyBoard());
            // Keep Kirin in hand after Princess's search for the opponent's Main Phase.
            return (EnemyBoard() && fuel) || (Bot.GetMonsterCount() == 0
                && (Hand(Sacred) || Grave(Sacred) || Hand(Ulcanix) || Hand(Ponix)));
        }

        private bool ArvataEffect()
        {
            return Ready() && (Card.Location == CardLocation.Grave || (Respond() && HasOtherFire()));
        }

        private bool RangbaliEffect()
        {
            return Ready() && (Card.Location == CardLocation.Hand || (Respond() && HasOtherFire()));
        }

        private bool CircleEffect()
        {
            if (!Ready())
                return false;
            if (Bot.GetFaceupMonsters().Any(EvasiveTarget))
                return true;
            if (Duel.LastChainPlayer == 0)
                return false;
            return (Field(Kirin) && !_kirinRevive && EnemyBoard())
                || (!Field(Sacred) && Grave(Sacred) && (Field(Ponix) || Field(Barong)))
                || (!_ponixSearch && Grave(Ponix) && !Field(Sanctuary));
        }

        private bool SkyBurnEffect()
        {
            if (Card.Location == CardLocation.Grave)
            {
                ChainInfo resolving = Duel.GetCurrentSolvingChainInfo();
                return resolving != null && resolving.ActivatePlayer == 1 && (Field(Sanctuary)
                    || Field(Island) || Field(Eternity));
            }
            return Ready() && EnemyBoard() && Duel.LastChainPlayer != 0
                && (Duel.Player == 0 || Respond() || Enemy.GetMonsterCount() > 0)
                && (KingsAtEight() < 2 || !Field(Sanctuary) || Field(Ponix) || Field(Barong)
                    || Bot.GetFaceupMonsters().Any(EvasiveTarget));
        }

        private bool SummonEternity()
        {
            // An empty opposing board is the signal to pass with Sanctuary live.
            if (Enemy.GetMonsterCount() == 0 || Field(Eternity))
                return false;
            if (Enemy.GetMonsterCount() == 1 && Field(Sanctuary) && Enemy.GetSpellCount() == 0
                && !Util.IsOneEnemyBetter())
                return false;
            return Pair(8, HighGarunix, Sacred, Ulcanix, Kirin);
        }

        private bool EternityEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location != CardLocation.MonsterZone)
                return true;
            if (ActivateDescription == Util.GetStringId(Eternity, 1))
                return Card.HasXyzMaterial() && Enemy.GetSpells().Any(c => c.IsFacedown()
                    || (!c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget()));
            return Enemy.GetMonsterCount() > 0 && (ActivateDescription == Util.GetStringId(Eternity, 0)
                || (ActivateDescription == -1 && AI.SelectingEffectYn));
        }

        private bool Link(int rating, params int[] ids)
        {
            List<ClientCard> materials = new List<ClientCard>();
            foreach (int id in ids)
            {
                ClientCard part = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(id) && !materials.Contains(c));
                if (part == null || !part.HasType(CardType.Effect))
                    return false;
                materials.Add(part);
            }
            if (Card.IsCode(Wolf) && !materials.All(Fire))
                return false;
            if (Card.IsCode(Linkuriboh) && materials[0].Level != 1)
                return false;
            if (Card.IsCode(Heatsoul) && (!materials.All(c => c.HasRace(CardRace.Cyberse))
                || materials.Select(c => c.Attribute).Distinct().Count() != materials.Count))
                return false;
            if (Util.GetLinkMaterials(materials, rating, ids.Length, ids.Length).Count == 0)
                return false;
            if (Card.IsCode(Wolf))
            {
                // Ponix will vacate its own zone as Linkuriboh's material. The
                // surviving High Garunix, by contrast, must not block Wolf's arrow.
                int available = Util.GetBotAvailZonesFromExtraDeck(materials, CardType.Link);
                int zone = WolfZone(available, materials);
                if (zone == 0)
                    return false;
                AI.SelectPlace(zone);
            }
            AI.SelectMaterials(materials);
            return true;
        }

        private int WolfZone(int available, IList<ClientCard> materials)
        {
            foreach (int zone in new[] { 5, 6 })
            {
                if ((available & (1 << zone)) == 0)
                    continue;
                ClientCard below = Bot.MonsterZone[zone == 5 ? 1 : 3];
                if (below == null || materials.Contains(below) || (below.IsCode(Ponix) && below.Level == 1))
                    return 1 << zone;
            }
            return 0;
        }

        private bool SummonWolf()
        {
            if (!Field(Ponix) || !Field(Sacred) || !Field(HighGarunix) || (!Grave(Ulcanix) && !Field(Ulcanix)))
                return false;
            if (Plan() == Route.PrincessSearch && Grave(Ulcanix))
                return Link(2, Sacred, HighGarunix);
            if (Field(Ulcanix) && ((Grave(Arvata) && _arvataRevive) || (Grave(Kirin) && _kirinRevive)) && !EnemyBoard()
                && Bot.HasInExtra(Princess) && Bot.HasInExtra(Linkuriboh) && Bot.HasInExtra(Amblowhale))
                return Link(2, Sacred, Ulcanix);
            return false;
        }

        private bool SummonLinkuriboh()
        {
            if (Hand(Original) && !_ponixSearch && !Field(Ponix) && Bot.HasInMonstersZone(Poplar, faceUp: true))
                return Link(1, Poplar);
            return Field(Wolf) && Bot.HasInExtra(Princess) && Link(1, Ponix);
        }

        private bool SummonPrincess()
        {
            if (Field(Princess))
                return false;
            if (_kirinRevive && Field(Linkuriboh) && Bot.HasInExtra(Heatsoul) && Link(3, Wolf, HighGarunix))
                return true;
            if (Grave(Poplar) && Grave(Arvata) && _arvataRevive && Link(3, Linkuriboh, Sacred, Ponix))
                return true;
            return Link(3, Wolf, Linkuriboh);
        }

        private bool SummonAmblowhale()
        {
            if (Field(Heatsoul))
                return Link(4, Princess, Heatsoul);
            if (Field(Arvata) && Link(4, Princess, HighGarunix))
                return true;
            return Grave(Poplar) && _arvataRevive && Link(4, Princess, Arvata);
        }

        private bool LinkuribohEffect()
        {
            return Ready() && Duel.Player == 1 && (Card.Location == CardLocation.MonsterZone
                || (Duel.Phase == DuelPhase.BattleStart && Field(Ponix)));
        }

        private bool PrincessEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Grave(Ulcanix) || Grave(Arvata) || Grave(Sacred) || Grave(Ponix) || Grave(Wolf);
            // Do not destroy Sanctuary's Xyz materials in the very same chain.
            return Enemy.GetMonsterCount() > 0 && !Duel.CurrentChainInfo.Any(link =>
                link.ActivatePlayer == 0 && link.IsActivateCode(Sanctuary));
        }

        private bool AmblowhaleEffect()
        {
            if (ActivateDescription == Util.GetStringId(Amblowhale, 1))
                return EnemyBoard();
            return ActivateDescription == Util.GetStringId(Amblowhale, 0) || Grave(Princess) || Grave(Wolf);
        }

        // Selection callbacks use the activation snapshot supplied by RouteExecutor.
        // Neither the last candidate nor the newest link identifies a resolving effect.
        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0)
            {
                if (link.IsActivateCode(Sanctuary) && desc == Util.GetStringId(Sanctuary, 0))
                    return !Field(Island);
                if (link.IsActivateCode(Ulcanix) && desc == Util.GetStringId(Ulcanix, 0))
                    return true;
                if (link.IsActivateCode(Kirin) && desc == Util.GetStringId(Kirin, 2))
                    return EnemyBoard();
                if (link.IsActivateCode(Heatsoul) && desc == Util.GetStringId(Heatsoul, 1))
                    return false;
            }
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                if (cardId == Linkuriboh)
                {
                    ClientCard wolf = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(Wolf));
                    if (wolf != null)
                        return available & wolf.GetLinkedZones() & Zones.MainMonsterZones;
                }
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == Ponix || cardId == Ulcanix) && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // Some cost prompts precede the link. Scope the choice to the
            // accepted spell and recheck the actual payment zone and offer.
            if (_paymentSpell != null && hint == HintMsg.ToGrave && min == 1 && max == 1 &&
                Duel.Player == 0 && Duel.SolvingChainIndex == 0 && !AI.HaveSelectedCards())
            {
                ClientCard spell = _paymentSpell;
                _paymentSpell = null;
                if (Duel.CurrentChain.Count == 0 || Duel.GetCurrentChainCard() == spell)
                {
                    bool hand = spell.IsCode(OneForOne);
                    ClientCard cost = cards.FirstOrDefault(c => c != null && c.Controller == 0 && c.Id == _paymentId &&
                        (hand ? c.Location == CardLocation.Hand : c.Location == CardLocation.MonsterZone && c.IsFaceup()));
                    if (cost != null) return new List<ClientCard> { cost };
                }
            }
            if (_protectIsland && hint == HintMsg.DestroyReplace)
            {
                _protectIsland = false;
                return Fuel(cards, min, max);
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        private IList<ClientCard> Fuel(IList<ClientCard> cards, int min, int max)
        {
            // Evade targeted negation/removal, then spend cards that replace themselves.
            return Prefer(cards.Where(c => c.Controller == 0 && Duel.ChainTargets.Contains(c)).ToList(),
                       min, max, Ponix, Ulcanix, Sacred, Kirin, Arvata, Rangbali, Barong)
                ?? Prefer(cards, min, max, Amblowhale, Barong, Ulcanix, Ponix, Kirin, Poplar, Arvata, Rangbali,
                    _CardId.AshBlossom, HighGarunix, Sacred, Eternity);
        }

        private IList<ClientCard> IslandFuel(IList<ClientCard> cards, int min, int max)
        {
            Route line = Plan();
            // The one-card line recycles Ponix next Standby. For Wolf, keep Ponix
            // on the board as Linkuriboh material by spending a FIRE from hand.
            if (line == Route.PrincessNegate || line == Route.Draw || (line == Route.BreakBoard && Field(Ulcanix)))
                return Prefer(cards, min, max, Ulcanix, Ponix, Barong, Kirin);
            if (Field(Linkuriboh) && Field(Ponix) && Grave(Poplar))
                return Prefer(cards, min, max, Ponix);
            if (line == Route.PrincessSearch || line == Route.BarongSearch)
            {
                IList<ClientCard> spare = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand
                    && Fire(c) && !c.IsCode(Sacred, HighGarunix, Kirin)).ToList();
                IList<ClientCard> pick = Prefer(spare, min, max, Barong, Ulcanix, Ponix, Poplar, Rangbali, Arvata, _CardId.AshBlossom);
                if (pick != null)
                    return pick;
            }
            if (Field(Ponix))
                return Prefer(cards, min, max, Ponix, Barong, Ulcanix, Kirin);
            IList<ClientCard> fire = cards.Where(c => c.Controller == 0 && Fire(c)).ToList();
            return Prefer(fire, min, max, Ulcanix, Barong, Kirin, Poplar, Arvata, Rangbali, _CardId.AshBlossom,
                Ponix, HighGarunix, Sacred) ?? Prefer(cards, min, max, _CardId.MaxxC);
        }

        private IList<ClientCard> SacredFuel(IList<ClientCard> cards, int min, int max)
        {
            Route line = Plan();
            IList<ClientCard> deck = cards.Where(c => c.Location == CardLocation.Deck).ToList();
            if (Duel.Player == 1 && Field(Sanctuary) && KingsAtEight() == 1 && Grave(HighGarunix) && !_kirinRevive)
                return Prefer(deck, min, max, Kirin) ?? Prefer(cards, min, max, Kirin, Barong, Arvata);
            if (Field(Linkuriboh) && Grave(Poplar) && Grave(Ponix) && !_arvataRevive && !EnemyBoard())
                return Prefer(deck, min, max, Arvata, Ulcanix, Barong);
            if (line == Route.Draw && Field(HighGarunix) && Grave(Ulcanix))
                return Prefer(deck, min, max, Kirin, Arvata, Barong);
            if (line == Route.BreakBoard && !_kirinRevive && Bot.Graveyard.Concat(Bot.Hand)
                .Any(c => c.HasSetcode(0x81) && c.IsMonster() && !c.IsCode(Kirin)))
                return Prefer(deck, min, max, Kirin) ?? Prefer(cards, min, max, Kirin, Ulcanix, Barong);
            if (line == Route.PrincessNegate && Field(HighGarunix) && Grave(Ulcanix))
                return Prefer(deck, min, max, Arvata) ?? Prefer(cards, min, max, Arvata, Barong);
            if (line == Route.BarongSearch)
                return Prefer(deck, min, max, Barong) ?? Prefer(cards, min, max, Barong, Kirin, Ponix);
            if (Bot.HasInDeck(HighGarunix) && !_ulcanixRecruit)
            {
                IList<ClientCard> recruit = Prefer(cards.Where(c => c.Location == CardLocation.MonsterZone).ToList(),
                    min, max, Ulcanix) ?? Prefer(deck, min, max, Ulcanix) ?? Prefer(cards, min, max, Ulcanix);
                if (recruit != null)
                    return recruit;
            }
            return Prefer(deck, min, max, Barong, Kirin, Arvata, Ponix, Rangbali, Ulcanix, HighGarunix)
                ?? Fuel(cards, min, max);
        }

        private IList<ClientCard> Search(int source, IList<ClientCard> cards, int min, int max)
        {
            if (source == Ponix)
            {
                if (!Field(Sanctuary) && !Hand(Sanctuary))
                    return Prefer(cards, min, max, Sanctuary, Island, SkyBurn, Circle);
                if (!Field(Island) && !Hand(Island) && Field(Sanctuary))
                    return Prefer(cards, min, max, Island, SkyBurn, Circle);
                return Prefer(cards, min, max, SkyBurn, Circle, Sanctuary, Island);
            }
            if (source == Wolf)
            {
                if (_kirinRevive && Grave(Kirin) && Field(HighGarunix))
                    return Prefer(cards, min, max, Kirin, Ponix);
                return Prefer(cards, min, max, Ponix, _CardId.AshBlossom, Kirin);
            }
            if (source == Ulcanix && !_ponixSearch && !Field(Ponix) && !Hand(Ponix))
                return Prefer(cards, min, max, Ponix, Sacred, Kirin);
            if (source == Island && !Field(Sacred) && !Hand(Sacred) && !Grave(Sacred))
                return Prefer(cards, min, max, Sacred, Ponix, Kirin, Ulcanix);
            if (!Hand(Kirin))
                return Prefer(cards, min, max, Kirin, Sacred, Ponix, Ulcanix, Arvata);
            if (source == Barong && !Field(Sanctuary))
                return Prefer(cards, min, max, Sanctuary, Ponix, Ulcanix);
            return Prefer(cards, min, max, Arvata, Rangbali, Ulcanix, Sacred, Ponix, SkyBurn);
        }

        private IList<ClientCard> Revive(int source, IList<ClientCard> cards, int min, int max)
        {
            if (source == Arvata)
            {
                if (Grave(Poplar) && Field(Linkuriboh))
                    return Prefer(cards, min, max, Ponix, Ulcanix, HighGarunix);
                return Prefer(cards, min, max, Ulcanix, Kirin, HighGarunix, Sacred, Ponix, Barong);
            }
            if (source == Kirin && Duel.Player == 0 && Field(HighGarunix) && Field(Ponix) && _ulcanixSearch)
                return Prefer(cards, min, max, Ulcanix, Arvata, Sacred);
            if (source == Kirin && Duel.Player == 1 && Field(Sanctuary) && KingsAtEight() == 1)
                return Prefer(cards, min, max, HighGarunix, Sacred, Arvata, Rangbali, Ponix);
            if (source == Princess)
            {
                if (_kirinRevive && Grave(Wolf) && Field(Linkuriboh))
                    return Prefer(cards, min, max, Wolf, Sacred);
                if ((Field(HighGarunix) || Grave(Poplar)) && Grave(Arvata) && _arvataRevive)
                    return Prefer(cards, min, max, Arvata, Sacred);
                if (!_ulcanixSearch && DefaultCheckWhetherBotCanSearch())
                    return Prefer(cards, min, max, Ulcanix, Arvata, Sacred, Ponix);
            }
            if (source == Eternity)
            {
                int count = Math.Min(max, cards.Where(c => c.Controller == 0).Distinct().Count());
                if (count < min)
                    return null;
                return Prefer(cards, count, max, Sacred, Arvata, Rangbali, HighGarunix, Kirin, Ulcanix, Ponix);
            }
            if (source == Amblowhale)
                return Prefer(cards, min, max, Princess, Wolf, Linkuriboh);
            if (!_ponixSearch && !Field(Sanctuary) && DefaultCheckWhetherBotCanSearch())
                return Prefer(cards, min, max, Ponix, Sacred, Arvata, Ulcanix, HighGarunix);
            if (source == Kirin && Duel.Player == 1)
                return Prefer(cards, min, max, Arvata, Rangbali, Sacred, Ulcanix, HighGarunix, Ponix);
            return Prefer(cards, min, max, Sacred, Arvata, HighGarunix, Kirin, Rangbali, Ulcanix, Ponix);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (hint == HintMsg.AddToHand && (source == Island || source == Ponix || source == Barong
                || source == Ulcanix || source == Wolf))
                return Search(source, cards, min, max);
            if (source == OneForOne && hint == HintMsg.ToGrave)
            {
                if (min == 1 && max == 1 && !Hand(Sacred) && !_ponixSearch && Live(Ponix))
                {
                    var hand = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand).Distinct().ToList();
                    if (hand.Count(c => c.IsCode(MaxxC)) >= 2 && hand.Any(c => c.IsCode(Arvata, Rangbali))
                        && !hand.Any(c => c.IsCode(Sacred, HighGarunix, Barong, Poplar)))
                        return Prefer(hand, min, max, MaxxC);
                }
                return Prefer(cards, min, max, Sacred, HighGarunix, Barong, Poplar, Rangbali, Arvata,
                    _CardId.MaxxC, _CardId.AshBlossom, Kirin, Ulcanix);
            }
            if (source == Poplar && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Original);
            if (source == Poplar && hint == HintMsg.Target)
                return Prefer(cards, min, max, Poplar);
            if (source == Original && (hint == HintMsg.ToGrave || hint == HintMsg.ToDeck))
                return Prefer(cards, min, max, Poplar);
            if (source == Original && hint == HintMsg.AddToHand)
                return Prefer(cards, min, max, Ponix, Poplar);
            if (source == Sanctuary)
            {
                if (hint == HintMsg.ToField)
                    return Prefer(cards, min, max, Island);
                if (hint == HintMsg.XyzMaterial)
                {
                    if (min == 0 && cancelable)
                        return new List<ClientCard>();
                    return Prefer(cards, min, max, Sacred, HighGarunix, Ulcanix, Kirin);
                }
            }
            if (hint == HintMsg.SpSummon)
            {
                switch (source)
                {
                    case Sanctuary: return Prefer(cards, min, max, Eternity);
                    case OneForOne:
                    case Original: return Prefer(cards, min, max, Ponix, Poplar);
                    case Ulcanix: return Prefer(cards, min, max, HighGarunix);
                    case Onslaught: return Prefer(cards, min, max, HighGarunix, Kirin, Ulcanix, Barong);
                    case Island: return Prefer(cards, min, max, Sacred, HighGarunix, Ulcanix, Ponix);
                    case HighGarunix: return Prefer(cards, min, max, Sacred, Arvata, Ulcanix, Ponix);
                    case Arvata:
                    case Circle:
                    case Kirin:
                    case Eternity:
                    case Princess:
                    case Amblowhale:
                        return Revive(source, cards, min, max);
                }
            }
            if (source == Eternity && (hint == HintMsg.RemoveXyz || hint == HintMsg.DeattachFrom
                || cards.All(c => c.Location == CardLocation.Overlay)))
                return Prefer(cards, min, max, Sacred, HighGarunix, Ulcanix, Kirin);
            if (hint != HintMsg.Destroy)
                return null;
            switch (source)
            {
                case Island: return IslandFuel(cards, min, max);
                case Sacred: return SacredFuel(cards, min, max);
                case Ulcanix:
                    return Prefer(cards, min, max, Princess, Barong, Ulcanix, Poplar, Arvata, Rangbali,
                        _CardId.AshBlossom, Kirin, Ponix, HighGarunix, Sacred);
                case Kirin:
                    if (RouteLink().ActivateLocation == CardLocation.Grave)
                        return Threat(cards, min, max);
                    return Fuel(cards, min, max);
                case SkyBurn:
                    // aux.SelectSameCount exposes one additional target per packet.
                    // Choose one pair and finish once the core permits it.
                    if (min == 0 && cancelable)
                        return new List<ClientCard>();
                    if (!_burnSelectedOwn)
                    {
                        IList<ClientCard> own = Fuel(cards, min, max);
                        if (own != null)
                        {
                            _burnSelectedOwn = true;
                            return own;
                        }
                    }
                    return Threat(cards, min, max);
                case Princess:
                    return Threat(cards, min, max) ?? Fuel(cards, min, max);
                case Eternity:
                case Amblowhale:
                    return Threat(cards, min, max);
                case Arvata:
                case Rangbali:
                case Circle:
                    return Fuel(cards, min, max);
            }
            return null;
        }
    }
}
