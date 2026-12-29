using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("MillenniumEXOD", "AI_MillenniumEXOD", "NotFinished")]
    public class MillenniumEXODExecutor : DefaultExecutor
    {
        public class CardId
        {
            // Monsters
            public const int LeftArm = 7902349; // Left Arm of the Forbidden One
            public const int RightLeg = 8124921; // Right Leg of the Forbidden One
            public const int LeftLeg = 44519536; // Left Leg of the Forbidden One
            public const int RightArm = 70903634; // Right Arm of the Forbidden One
            public const int Head = 33396948; // Exodia the Forbidden One
            public const int Heart = 54475145; // Heart of the Blue-Eyes
            public const int Sengenjin = 38775407; // Sengenjin Wakes from a Millennium
            public const int Gaia = 73129314; // Heart of Gaia
            public const int Golem = 74169516; // Golem that Guards the Millennium Treasures
            public const int Shield = 1164211; // Shield of the Millennium Dynasty
            public const int Maiden = 37552929; // Maiden of the Millennium Moon
            public const int Ash = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int Temple = 63017368; // Wedju Temple
            public const int Blaze = 402416; // Obliterate!!! Blaze
            public const int Ankh = 37613663; // Millennium Ankh
            public const int CalledBy = 24224830; // Called by the Grave

            // Trap Cards
            public const int Fires = 23617756; // Exxod Fires of Rage
            public const int Imperm = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Exodia = 83257450; // The Unstoppable Exodia Incarnate

            // Other card references
            public const int Phantom = 80453041; // Phantom of Yubel
            public const int Agido = 62320425; // Agido the Ancient Sentinel
            public const int Kelbek = 25926710; // Kelbek the Ancient Vanguard
            public const int ShaddollBeast = 3717252; // Shaddoll Beast
            public const int RyzealCross = 6798031; // Ryzeal Cross
            public const int ShangriIra = 73542331; // Kashtira Shangri-Ira
            public const int Unicorn = 68304193; // Kashtira Unicorn
        }

        private static readonly int[] Pieces = { CardId.LeftArm, CardId.RightArm, CardId.LeftLeg, CardId.RightLeg, CardId.Head };
        private static readonly int[] Starters = { CardId.Shield, CardId.Sengenjin, CardId.Golem };
        private static readonly int[] TempleMonsters = { CardId.Shield, CardId.Sengenjin, CardId.Golem, CardId.Heart, CardId.Gaia, CardId.Maiden };
        private readonly HashSet<int> _summonAttempts = new HashSet<int>();
        private readonly HashSet<ClientCard> _boosted = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _piercing = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _newBackrow = new HashSet<ClientCard>();
        private ClientCard _blazeTarget;
        private ClientCard _spentCross;
        private ChainInfo _crossDetach;
        private bool _crossPlacementUsed;
        private ClientCard _normalAttempt;
        private int _ownSummons;
        private bool _phantomUsed;
        private bool _shangriStandbyUsed;
        private bool _firesSweepUsed;
        private bool _heartUsed;
        private bool _templeUsed;
        private bool _golemPlacementUsed;
        private bool _shieldPlacementUsed;
        private bool _ankhLock;

        public MillenniumEXODExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Exodia, ExodiaEffect);
            AddExecutor(ExecutorType.Activate, CardId.CalledBy, CalledBy);
            AddExecutor(ExecutorType.Activate, CardId.Ash, Ash);
            AddExecutor(ExecutorType.Activate, CardId.Imperm, DefaultInfiniteImpermanence);
            AddExecutor(ExecutorType.Activate, CardId.Gaia, GaiaNegate);
            AddExecutor(ExecutorType.Activate, CardId.MaxxC, DefaultMaxxC);
            AddExecutor(ExecutorType.Activate, CardId.Fires, FiresEffect);
            AddExecutor(ExecutorType.Activate, CardId.Heart, HeartEffect);

            // Put a free negate online as soon as the alternate summon is live.
            AddExecutor(ExecutorType.Summon, CardId.Gaia, SummonGaia);
            AddExecutor(ExecutorType.Activate, CardId.Golem, FreeGolem);
            AddExecutor(ExecutorType.Activate, CardId.Temple, PairStarters);
            AddExecutor(ExecutorType.Activate, CardId.Shield, PlaceOrSummon);
            AddExecutor(ExecutorType.Activate, CardId.Sengenjin, PlaceOrSummon);
            AddExecutor(ExecutorType.Activate, CardId.Temple, TempleEffect);
            AddExecutor(ExecutorType.Activate, CardId.Golem, PlaceOrSummon);
            AddExecutor(ExecutorType.Activate, CardId.Maiden, MaidenEffect);
            AddExecutor(ExecutorType.Activate, CardId.Ankh, ActivateAnkh);
            AddExecutor(ExecutorType.Repos, CardId.Exodia, RepositionExodia);
            AddExecutor(ExecutorType.Repos, CardId.Golem, DefaultMonsterRepos);
            AddExecutor(ExecutorType.Repos, CardId.Sengenjin, DefaultMonsterRepos);
            AddExecutor(ExecutorType.Activate, CardId.Blaze, ActivateSetBlaze);
            AddExecutor(ExecutorType.Activate, CardId.Blaze, ActivateBlaze);
            // A Set Called by cannot answer Veiler this turn. Prefer Fires
            // for its later GY effect, then any other actual legal Set offer.
            AddExecutor(ExecutorType.SpellSet, CardId.Fires, SetBlazeFuel);
            AddExecutor(ExecutorType.SpellSet, () => !Card.IsCode(CardId.CalledBy) && SetBlazeFuel());
            AddExecutor(ExecutorType.SpellSet, CardId.CalledBy, SetBlazeFuel);
            AddExecutor(ExecutorType.GoToBattlePhase, ReadyToBattle);
            AddExecutor(ExecutorType.SpellSet, CardId.Ankh, SetDelayedAnkh);
            AddExecutor(ExecutorType.SpellSet, CardId.Fires, SetDefense);
            AddExecutor(ExecutorType.SpellSet, CardId.Imperm, SetDefense);
            AddExecutor(ExecutorType.SpellSet, CardId.CalledBy, SetDefense);
            AddExecutor(ExecutorType.SpellSet, CardId.Ankh, SetBackupAnkh);
            AddExecutor(ExecutorType.SpellSet, SetUnderFragrance);
        }

        // Normal Summon success updates LastSummonedCards without a separate
        // executor callback. Confirm it before later chains or moves replace it.
        public override void OnSummoning()
        {
            base.OnSummoning();
            _normalAttempt = Duel.SummoningCards.LastOrDefault(c => c != null && c.Controller == 0);
        }

        private void ObserveNormalSummon()
        {
            if (_normalAttempt == null || !Duel.LastSummonedCards.Contains(_normalAttempt)) return;
            _ownSummons++;
            _normalAttempt = null;
        }

        public override void OnSpSummoned()
        {
            base.OnSpSummoned();
            _ownSummons += Duel.LastSummonedCards.Count(c => c != null && c.Controller == 0);
            _normalAttempt = null;
        }

        // All observed flags are per duel. A placement is not a summon attempt.
        // Spend hard once-per-turn uses on chaining, even when Ash stops the add.
        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            ObserveNormalSummon();
            if (card == null) return;
            if (player == 1 && card.IsCode(CardId.Phantom)) _phantomUsed = true;
            if (player != 0) return;
            if (card.IsCode(CardId.Fires) && card.Location == CardLocation.SpellZone)
                _firesSweepUsed = true;
            if (card.IsCode(CardId.Heart) && card.Location == CardLocation.Hand)
                _heartUsed = true;
            if (card.IsCode(CardId.Golem) && card.Location == CardLocation.Hand)
                _golemPlacementUsed = true;
            if (card.IsCode(CardId.Shield) && card.Location == CardLocation.Hand)
                _shieldPlacementUsed = true;
            if (_ankhLock && card.IsCode(Starters) && card.Location == CardLocation.Hand)
                _crossPlacementUsed = true;
            if (card.IsCode(Starters) && card.Location == CardLocation.SpellZone)
                _summonAttempts.Add(card.Id);
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null) return;
            if (link.ActivatePlayer == 1 && link.IsActivateCode(CardId.ShangriIra)
                && link.ActivateLocation == CardLocation.MonsterZone
                && link.ActivateDescription == Util.GetStringId(CardId.ShangriIra, 0))
                _shangriStandbyUsed = true;
            if (link.ActivatePlayer != 0) return;
            // If the discard was observed before the link, the card is already
            // in the GY. Only a confirmed search description proves use here.
            if (link.IsActivateCode(CardId.Heart) && link.ActivateDescription == Util.GetStringId(CardId.Heart, 0))
                _heartUsed = true;
            // Only Temple's placement ignition spends the shared use. The
            // initial Field Spell activation has no such description.
            if (link.IsActivateCode(CardId.Temple) && link.ActivateDescription == Util.GetStringId(CardId.Temple, 0))
                _templeUsed = true;
            if (Duel.IsCurrentSolvingChainNegated())
            {
                if (link == _crossDetach) _spentCross = ActiveCross();
                return;
            }

            if (link.IsActivateCode(CardId.Ankh)) _ankhLock = true;
            if (link.IsActivateCode(CardId.Exodia) && link.ActivateDescription == Util.GetStringId(CardId.Exodia, 0))
                _boosted.Add(link.RelatedCard);
            if (link.IsActivateCode(CardId.Blaze) && _blazeTarget != null && _blazeTarget.Location == CardLocation.MonsterZone)
                _piercing.Add(_blazeTarget);
        }

        public override void OnChainEnd()
        {
            _blazeTarget = null;
            _crossDetach = null;
            base.OnChainEnd();
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            ObserveNormalSummon();
            if (card != null && currentControler == 0 && currentLocation == (int)CardLocation.SpellZone
                && previousLocation != currentLocation) _newBackrow.Add(card);
            if (previousLocation == (int)CardLocation.MonsterZone && currentLocation != previousLocation)
                ForgetMonster(card);
            if (card == _spentCross && previousLocation != currentLocation) _spentCross = null;
            // Cross has no separate chain link. Look for an opposing detach
            // during our monster's resolution and negation of that same link.
            if (previousControler == 1 && previousLocation == (int)CardLocation.Overlay
                && currentLocation != previousLocation && ActiveCross() != null)
            {
                ChainInfo link = Duel.GetCurrentSolvingChainInfo();
                if (link != null && link.ActivatePlayer == 0 && (link.ActivateType & (int)CardType.Monster) != 0)
                    _crossDetach = link;
            }
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if ((currentPosition & (int)CardPosition.FaceDown) != 0) ForgetMonster(card);
        }

        private void ForgetMonster(ClientCard card)
        {
            _piercing.Remove(card);
            _boosted.Remove(card);
            if (_blazeTarget == card) _blazeTarget = null;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _summonAttempts.Clear();
            _boosted.Clear();
            _newBackrow.Clear();
            _spentCross = null;
            _crossDetach = null;
            _crossPlacementUsed = false;
            _normalAttempt = null;
            _ownSummons = 0;
            _phantomUsed = false;
            _shangriStandbyUsed = false;
            _firesSweepUsed = false;
            if (Duel.Turn <= 1) _piercing.Clear();
            _blazeTarget = null;
            _heartUsed = false;
            _templeUsed = false;
            _golemPlacementUsed = false;
            _shieldPlacementUsed = false;
            _ankhLock = false;
        }

        // Predict only the deterministic prefix from one offered starter. The
        // longest route is Golem -> Temple -> Sengenjin -> Heart -> Ankh. No queued moves,
        // recursive search or future draws. Recapture after every offer.
        private sealed class Opening
        {
            public readonly bool Reveal, CanAdd, Heart, Shield, Temple, Spare;
            public readonly int Life, FreeZones, TempleTarget;

            public Opening(bool reveal, bool canAdd, bool heart, bool shield, bool sengenjin,
                bool temple, bool spare, int life, int freeZones)
            {
                Reveal = reveal;
                CanAdd = canAdd;
                Heart = heart;
                Shield = shield;
                Temple = temple;
                Spare = spare;
                Life = life;
                FreeZones = freeZones;
                // Both continuations need exactly one summon after Temple.
                // If Ash has stopped Shield, its hard once-per-turn stays spent.
                TempleTarget = shield ? CardId.Shield : sengenjin && heart ? CardId.Sengenjin : 0;
            }

            public bool CanReachAnkh(int starter)
            {
                if (Reveal) return FreeZones >= 2;
                if (!CanAdd) return false;
                int payments = 1;
                if (starter == CardId.Golem)
                {
                    if (!Spare || !Temple || TempleTarget == 0) return false;
                    payments++;
                }
                if (starter == CardId.Sengenjin && !Heart)
                {
                    if (!Shield) return false;
                    payments++;
                }
                // Reserve a monster zone for Incarnate and enough life to live
                // through its mandatory 1000 LP loss on the next Standby.
                return Life - 2000 * payments > 1000 && FreeZones > payments;
            }
        }

        private bool InDeck(int id)
        {
            return !Bot.DeckTrackingActive || Bot.HasInDeck(id);
        }

        private bool CanPayTowardAnkh(int proposedRecovery)
        {
            // Ankh reveals the five original Monster Cards. Temple's face-up
            // Continuous Spells count. A face-down, lost or stolen limb does not.
            if (!Bot.ExtraDeck.Any(c => c.Id == 0 || c.IsCode(CardId.Exodia))
                || Util.GetBotAvailZonesFromExtraDeck(CardType.Fusion) == 0) return false;
            var field = Bot.GetMonsters().Concat(Bot.GetSpells()).ToList();
            foreach (int id in Pieces)
            {
                if (id == proposedRecovery || Bot.HasInHand(id)) continue;
                ClientCard placed = field.FirstOrDefault(c => c.IsCode(id));
                if (placed != null)
                {
                    if (placed.Controller != 0 || !placed.IsFaceup()) return false;
                    continue;
                }
                // This list has one copy of each name. After recovery, check
                // the observed destination again rather than assuming success.
                if (Bot.HasInGraveyardOrInBanished(id) || !Bot.DeckTrackingActive || !Bot.HasInDeck(id)) return false;
            }
            return true;
        }

        private Opening ObserveOpening(ClientCard source, int proposedRecovery = 0)
        {
            bool add = DefaultCheckWhetherBotCanSearch() && InDeck(CardId.Ankh) && CanPayTowardAnkh(proposedRecovery);
            bool heart = !_heartUsed && InDeck(CardId.Heart) && !DefaultCheckWhetherCardIdIsNegated(CardId.Heart);
            bool shield = LiveStarter(CardId.Shield) && (InDeck(CardId.Shield)
                || _shieldPlacementUsed && Bot.HasInHand(CardId.Shield) && Bot.HasInDeck(TempleMonsters));
            bool sengenjin = LiveStarter(CardId.Sengenjin) && InDeck(CardId.Sengenjin);
            int occupied = Bot.GetSpellCountWithoutField();
            if (source.Location == CardLocation.SpellZone && (source.IsCode(CardId.Golem)
                || source.IsCode(CardId.Sengenjin) && _shieldPlacementUsed)) occupied--;
            bool temple = !_templeUsed && occupied <= 3
                && (Bot.HasInHandOrInSpellZone(CardId.Temple) || InDeck(CardId.Temple));
            return new Opening(Bot.HasInHand(CardId.Ankh), add, heart, shield, sengenjin, temple,
                proposedRecovery != 0 || Bot.Hand.Any(c => c != source && c.IsMonster()),
                Bot.LifePoints, Bot.MonsterZone.Take(5).Count(c => c == null));
        }

        private bool FreeGolem()
        {
            return Bot.HasInHand(CardId.Ankh) && PlaceOrSummon();
        }

        private bool PlaceOrSummon()
        {
            if (DefaultCheckWhetherCardIsNegated(Card) || _summonAttempts.Contains(Card.Id)) return false;
            bool hand = Card.Location == CardLocation.Hand;
            if (hand)
            {
                if (Card.IsCode(CardId.Shield) && _shieldPlacementUsed) return false;
                if (!Matches(0) || Bot.HasInSpellZone(Card.Id, faceUp: true) || Bot.GetSpellCountWithoutField() >= 5)
                    return false;
                if (_ankhLock) return PlaceBeforeCross();
            }
            else if (_ankhLock || Card.Location != CardLocation.SpellZone || !Matches(1) || DefaultSpellWillBeNegated(Card)
                || DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return false;

            Opening line = ObserveOpening(Card);
            if (line.Reveal && enemyResolvedEffectIdList.Contains(CardId.MaxxC)) return false;
            if (line.Reveal && Card.IsCode(CardId.Sengenjin) && ReserveFourthSummon()) return false;
            if (!line.Reveal && (Bot.HasInSpellZone(CardId.Ankh) || Bot.HasInMonstersZone(CardId.Exodia, faceUp: true)))
                return false;
            if (!line.Reveal && !line.Heart && _shieldPlacementUsed && Card.IsCode(CardId.Sengenjin))
            {
                if (!hand && BankShieldBehindGaia() && line.CanReachAnkh(CardId.Sengenjin)) return true;
                return ReachShieldViaTemple(line);
            }
            return line.CanReachAnkh(Card.Id);
        }

        private bool BankShieldBehindGaia()
        {
            // Gaia used the last spare monster. It may send Sengenjin away
            // on the opponent's turn, so secure Shield before spending that
            // body. Its hand placement will be available again next turn.
            return Duel.Turn == 1 && Duel.Player == 0 && Duel.Phase == DuelPhase.Main1
                && _heartUsed && _shieldPlacementUsed && !Bot.Hand.Any(c => c.IsMonster())
                && LiveStarter(CardId.Shield) && InDeck(CardId.Shield)
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Gaia) && !DefaultCheckWhetherCardIsNegated(c))
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone);
        }

        private bool ReachShieldViaTemple(Opening line)
        {
            // Shield's hand placement and its summon have separate limits.
            // After a stopped placement only Temple can put it back in play.
            if (!line.Temple || !line.CanReachAnkh(CardId.Sengenjin) || FragranceActive()
                || DefaultSpellWillBeNegated(Card)) return false;
            ClientCard temple = Bot.GetFieldSpellCard() ?? Bot.Hand.FirstOrDefault(c => c.IsCode(CardId.Temple));
            if (temple != null)
            {
                // Use Temple directly with a hand monster. If Sengenjin is
                // already placed it can free the second slot or fetch Shield
                // as material, leaving another Millennium monster in the Deck.
                return temple.IsCode(CardId.Temple) && !DefaultSpellWillBeNegated(temple)
                    && Card.Location == CardLocation.SpellZone && (!line.Spare || Bot.GetSpellCountWithoutField() > 3)
                    && Bot.GetCardCountInDeck(TempleMonsters) > 1;
            }
            // Sengenjin -> Golem -> Temple -> Shield costs three payments.
            // A Golem already in hand can use Sengenjin as Temple material.
            if (!line.Spare || line.Life <= 7000 || line.FreeZones < 4
                || _golemPlacementUsed || !LiveStarter(CardId.Golem)) return false;
            if (Bot.HasInHand(CardId.Golem))
                return Card.Location == CardLocation.SpellZone && Bot.Hand.Count(c => c.IsMonster()) == 1
                    && Bot.GetCardCountInDeck(TempleMonsters) > 1;
            return InDeck(CardId.Golem);
        }

        private bool ReserveFourthSummon()
        {
            // A gratuitous Sengenjin would make Incarnate summon five. Keep
            // Golem's protection and avoid that exposure under a GY redirect.
            ObserveNormalSummon();
            if (_ownSummons != 3 || Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || Duel.MainPhase == null
                || Bot.HasInMonstersZone(CardId.Exodia, faceUp: true)
                || !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.MonsterZone)
                || !Duel.MainPhase.ActivableCards.Any(c => c.Location == CardLocation.Hand && c.IsCode(CardId.Ankh)
                    && !DefaultSpellWillBeNegated(c) && !DefaultCheckWhetherSpellActivateWillBeNegated(c))
                || !CanPayTowardAnkh(0)) return false;
            if (Bot.HasInMonstersZone(CardId.Gaia, notDisabled: true, faceUp: true)
                && Bot.GetSpells().Any(c => IsHighMonsterCard(c) && !DefaultCheckWhetherBotWillBeBanished(c))) return false;
            if (Duel.Turn == 1 || !Duel.MainPhase.CanBattlePhase) return true;

            // Retain a possible finish with attackers Ankh leaves on the field.
            var attacks = Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked && c.HasSetcode(0x1ae))
                .Select(c => c.GetAttackPower()).ToList();
            if (!DefaultCheckWhetherCardIdIsNegated(CardId.Exodia)) attacks.Add(Bot.LifePoints);
            if (Enemy.GetMonsterCount() == 0 && attacks.Sum() >= Enemy.LifePoints) return true;
            int extra = YGOSharp.OCGWrapper.NamedCard.Get(CardId.Sengenjin).Attack;
            if (Enemy.GetMonsterCount() == 1 && Enemy.HasDefendingMonster())
            {
                ClientCard defender = Enemy.GetMonsters()[0];
                if (!CanClearDefense(defender) || DirectFinishAfterDefense(attacks, defender)) return true;
                attacks.Add(extra);
                return !DirectFinishAfterDefense(attacks, defender);
            }
            attacks.Add(extra);
            var blockers = Enemy.GetMonsters().Select(c => c.IsFaceup() && c.IsAttack() ? c.GetAttackPower() : int.MaxValue)
                .OrderBy(power => power).Concat(Enumerable.Repeat(0, attacks.Count));
            return attacks.OrderByDescending(power => power).Zip(blockers, (power, block) => Math.Max(0, power - block))
                .Sum() < Enemy.LifePoints;
        }

        private bool ProtectedShangriIra(ClientCard defender)
        {
            return defender.IsFaceup() && defender.IsDefense() && defender.IsCode(CardId.ShangriIra)
                && defender.OverlayCount > 0 && !DefaultCheckWhetherCardIsNegated(defender);
        }

        private bool CanClearDefense(ClientCard defender)
        {
            return defender.IsFaceup() && defender.IsDefense() && !defender.IsMonsterInvincible()
                && !defender.IsMonsterDangerous() && !ProtectedShangriIra(defender);
        }

        private bool DirectFinishAfterDefense(IList<int> attacks, ClientCard defender)
        {
            // Preserve the strongest attacks for the player. Equal ATK and
            // DEF cannot clear the way for the remaining direct attacks.
            int defense = GetBattleTargetPower(defender);
            int cost = attacks.Where(power => power > defense).DefaultIfEmpty(0).Min();
            return cost > 0 && attacks.Sum() - cost >= Enemy.LifePoints;
        }

        private ClientCard ActiveCross()
        {
            ClientCard field = Enemy.GetFieldSpellCard();
            return field != null && field.IsFaceup() && field.IsCode(CardId.RyzealCross)
                && !DefaultSpellWillBeNegated(field) ? field : null;
        }

        private bool CrossCanNegate()
        {
            ClientCard cross = ActiveCross();
            return cross != null && cross != _spentCross
                && Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Xyz) && c.HasSetcode(0x1be) && c.OverlayCount > 0);
        }

        private bool PlaceBeforeCross()
        {
            // Ankh still permits placing a Continuous Spell. Offer Cross one
            // monster effect before Incarnate needs its ATK boost in battle.
            if (_crossPlacementUsed || !ReadyToBattle() || Duel.MainPhase == null || !Duel.MainPhase.CanBattlePhase)
                return false;
            return CrossCanNegate() && Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Exodia) && c.IsAttack()
                && !c.Attacked && !_boosted.Contains(c) && !DefaultCheckWhetherCardIsNegated(c));
        }

        private bool Matches(int offset)
        {
            return ActivateDescription <= 0 || ActivateDescription == Util.GetStringId(Card.Id, offset);
        }

        private bool HeartEffect()
        {
            if (_ankhLock || DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Card.Location == CardLocation.Grave) return Matches(1) && !CanSweepPhantom();
            return Card.Location == CardLocation.Hand && Matches(0) && !_heartUsed && InDeck(CardId.Ankh)
                && DefaultCheckWhetherBotCanSearch() && (!Bot.HasInHand(CardId.Ankh) || !Bot.HasInGraveyard(CardId.Heart));
        }

        private bool LivePhantom(ClientCard monster)
        {
            return !_phantomUsed && monster.IsFaceup() && monster.IsCode(CardId.Phantom)
                && !DefaultCheckWhetherCardIsNegated(monster);
        }

        private bool CanSweepPhantom()
        {
            // Phantom can tribute itself before Heart sends it, even if its
            // rewrite is negated. Save the revival when an older Fires can
            // clear Phantom instead. Reassess the actual trap offer separately.
            if (_firesSweepUsed || !Enemy.GetMonsters().Any(LivePhantom)
                || !Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Exodia) && c.Level >= 10)) return false;
            return Bot.GetSpells().Any(c => c.IsCode(CardId.Fires) && c.IsFacedown() && !_newBackrow.Contains(c)
                && !DefaultTrapWillBeNegated(c) && !DefaultCheckWhetherSpellActivateWillBeNegated(c));
        }

        private bool LiveStarter(int id)
        {
            return !_summonAttempts.Contains(id) && !Bot.HasInSpellZone(id, faceUp: true)
                && !DefaultCheckWhetherCardIdIsNegated(id);
        }

        private bool PairStarters()
        {
            // Spending the only monster on its own placement would strand
            // Temple after Ash. Place both first, then offer Shield the first
            // payment and keep Sengenjin -> Heart as the interrupted route.
            if (_ankhLock || Bot.HasInHandOrInSpellZone(CardId.Ankh)
                || Bot.HasInMonstersZone(CardId.Exodia, faceUp: true)) return false;
            var monsters = Bot.Hand.Where(c => c.IsMonster()).ToList();
            if (monsters.Count != 1 || !monsters[0].IsCode(CardId.Shield, CardId.Sengenjin)) return false;
            int partner = monsters[0].IsCode(CardId.Shield) ? CardId.Sengenjin : CardId.Shield;
            Opening line = ObserveOpening(Card);
            return line.Temple && line.CanAdd && line.Heart && line.Life > 5000 && line.FreeZones >= 2
                && LiveStarter(monsters[0].Id) && LiveStarter(partner) && InDeck(partner) && TempleEffect();
        }

        private bool TempleEffect()
        {
            if (Card.Location == CardLocation.Hand)
                return DefaultField() && !_ankhLock;
            // A previously Set Temple already occupies its own Field Zone.
            if (Card.IsFacedown()) return Card == Bot.GetFieldSpellCard() && !_ankhLock;
            if (_ankhLock || _templeUsed || !Matches(0) || DefaultSpellWillBeNegated(Card) || Bot.GetSpellCountWithoutField() > 3)
                return false;
            if (!Bot.HasInHand(CardId.Ankh))
            {
                // A Set Ankh cannot pay the reveal. Our placed starter would
                // wait for that Ankh anyway, so save the hand material until
                // an interruption actually leaves us needing a replacement.
                if (Bot.HasInSpellZone(CardId.Ankh) || CanUseBlazeBeforeTemple()) return false;
                Opening line = ObserveOpening(Card);
                return line.TempleTarget != 0 && line.CanReachAnkh(line.TempleTarget);
            }
            if (enemyResolvedEffectIdList.Contains(CardId.MaxxC)) return false;
            bool live = Starters.Any(id => LiveStarter(id) && InDeck(id));
            if (live && !LiveStarter(CardId.Shield) && !LiveStarter(CardId.Golem) && ReserveFourthSummon()) return false;
            bool spare = Bot.Hand.Any(c => c.IsCode(Pieces) || c.IsCode(Starters) || c.IsCode(CardId.Maiden));
            return live && spare;
        }

        private bool MaidenEffect()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Card.Location == CardLocation.SpellZone) return !_ankhLock && Matches(1);
            return Card.Location == CardLocation.Hand && Matches(0) && !Bot.HasInSpellZone(CardId.Maiden)
                && Bot.GetSpellCountWithoutField() < 4 && !WouldBlockDelayedTemple();
        }

        private bool ActivateAnkh()
        {
            if (_ankhLock || DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return false;
            // Each extra body costs another 1000 every Standby.
            int copies = Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.Exodia));
            return copies == 0 || Bot.LifePoints > (copies + 1) * 1000 || ExtraIncarnateFinishes();
        }

        private bool ExtraIncarnateFinishes()
        {
            if (Duel.Player != 0 || Duel.Turn <= 1 || Duel.Phase != DuelPhase.Main1
                || !Duel.MainPhase.CanBattlePhase || !Enemy.IsFieldEmpty()
                || DefaultCheckWhetherCardIdIsNegated(CardId.Exodia)) return false;
            // Recompute after each actual reposition. Ankh shuffles away all
            // face-up attackers except Millennium and original Level 10+ Exodia.
            int current = 0;
            int afterAnkh = Bot.LifePoints;
            foreach (ClientCard attacker in Bot.GetFaceupMonsters())
            {
                if (!attacker.IsAttack() || attacker.Attacked) continue;
                int power = ProjectedAttack(attacker);
                current += power;
                if (attacker.HasSetcode(0x1ae) || attacker.HasSetcode(0xde) && attacker.Data.Level >= 10)
                    afterAnkh += power;
            }
            return current < Enemy.LifePoints && afterAnkh >= Enemy.LifePoints;
        }

        private bool SummonGaia()
        {
            return !_ankhLock && (Bot.MonsterZone.Take(5).Count(c => c == null) > 1 || !Bot.HasInHand(CardId.Ankh))
                && Bot.GetMonsters().Concat(Enemy.GetMonsters()).Concat(Bot.GetSpells()).Concat(Enemy.GetSpells())
                    .Any(IsHighMonsterCard);
        }

        private static bool IsHighMonsterCard(ClientCard card)
        {
            if (!card.IsFaceup() || !card.HasOriginalType(CardType.Monster)) return false;
            return (card.Location == CardLocation.MonsterZone ? card.Level : card.Data?.Level ?? 0) >= 5;
        }

        private bool GaiaNegate()
        {
            if (Card.Location != CardLocation.MonsterZone || Duel.LastChainPlayer != 1
                || !Matches(2) || DefaultCheckWhetherCardIsNegated(Card)) return false;
            var costs = Bot.GetMonsters().Concat(Bot.GetSpells()).Where(c => c != Card && IsHighMonsterCard(c)
                && !c.IsCode(CardId.Exodia) && !PendingSummon(c) && !DefaultCheckWhetherBotWillBeBanished(c)).ToList();
            return costs.Count > 1 || costs.Count == 1 && !LetKelbekReturnStarter(costs[0]);
        }

        private bool LetKelbekReturnStarter(ClientCard cost)
        {
            // Sending the same spent body loses our next-turn starter and
            // destroying Kelbek enables its GY mill before Ankh can resolve.
            if (Duel.Player != 0 || Duel.Turn != 1 || Duel.Phase != DuelPhase.Main1 || _ankhLock
                || !Bot.HasInHand(CardId.Ankh) || cost.Location != CardLocation.MonsterZone
                || !cost.IsCode(CardId.Shield, CardId.Sengenjin) || !_summonAttempts.Contains(cost.Id)) return false;
            ChainInfo link = Duel.CurrentChainInfo.LastOrDefault();
            return link != null && link.ActivatePlayer == 1 && link.IsActivateCode(CardId.Kelbek)
                && link.ActivateLocation == CardLocation.Hand && link.ActivateDescription == Util.GetStringId(CardId.Kelbek, 0)
                && link.Targets.Contains(cost) && CanPayTowardAnkh(0);
        }

        private bool PendingSummon(ClientCard card)
        {
            // These lower links need the exact Continuous Spell to stay related.
            // Sending it for Gaia would stop its summon and search even if Gaia
            // successfully negates Ash. Another copy is still expendable.
            return card.Location == CardLocation.SpellZone && Duel.CurrentChainInfo.Any(link =>
                link.ActivatePlayer == 0 && link.ActivateLocation == CardLocation.SpellZone
                && link.IsActivateCode(Starters) && link.RelatedCard == card);
        }

        private bool Ash()
        {
            return Duel.LastChainPlayer == 1 && Duel.GetCurrentChainCard() != null && DefaultAshBlossomAndJoyousSpring();
        }

        private bool CalledBy()
        {
            ChainInfo link = Duel.CurrentChainInfo.LastOrDefault();
            if (link == null || link.ActivatePlayer != 1 || DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                || DefaultSpellWillBeNegated(Card)) return false;
            ClientCard target = CalledByTarget(Duel.CurrentChainInfo.Count - 1);
            // A GY draw or a Spell can sit above either five-card mill. Keep
            // a direct answer to other monsters (e.g. Ash) ahead of this line.
            if ((target == null || link.IsActivateCode(CardId.ShaddollBeast) && link.ActivateLocation == CardLocation.Grave)
                && !_ankhLock && !Bot.HasInMonstersZone(CardId.Exodia, faceUp: true)
                && Bot.HasInDeck(Pieces) && (Bot.HasInHandOrInSpellZone(CardId.Ankh) || InDeck(CardId.Ankh))
                && CanPayTowardAnkh(0))
            {
                for (int i = Duel.CurrentChainInfo.Count - 2; i >= 0; i--)
                {
                    ChainInfo lower = Duel.CurrentChainInfo[i];
                    if (!lower.IsActivateCode(CardId.Agido, CardId.Kelbek) || lower.ActivateLocation != CardLocation.Grave
                        || lower.ActivateDescription != Util.GetStringId(lower.ActivateId, 1)) continue;
                    ClientCard miller = CalledByTarget(i);
                    if (miller == null) continue;
                    target = miller;
                    break;
                }
            }
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private ClientCard CalledByTarget(int index)
        {
            ChainInfo link = Duel.CurrentChainInfo[index];
            int name = link.ActivateOriginalCodeRule;
            if (link.ActivatePlayer != 1 || name == 0 || (link.ActivateType & (int)CardType.Monster) == 0
                || Duel.NegatedChainIndexList.Contains(index + 1) || DefaultCheckWhetherCardIdIsNegated(name)
                || Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 0 && c.IsActivateCode(CardId.CalledBy)
                    && c.Targets.Any(t => t.OriginalCodeRule == name))) return null;
            return Enemy.Graveyard.FirstOrDefault(c => c.OriginalCodeRule == name && !c.IsDisabled());
        }

        private bool NeedPieceForTemple()
        {
            if (Duel.Player != 0 || _ankhLock || _templeUsed
                || Bot.HasInHandOrInSpellZone(CardId.Ankh) || Bot.HasInMonstersZone(CardId.Exodia, faceUp: true))
                return false;

            // Only project this one add for Fires' choice. If another piece
            // would still be stranded, recover them together instead.
            ClientCard piece = Bot.Graveyard.FirstOrDefault(c => c.IsCode(Pieces));
            int recovery = piece != null ? piece.Id : Pieces.FirstOrDefault(id => Bot.DeckTrackingActive && Bot.HasInDeck(id));
            if (recovery == 0) return false;
            var monsters = Bot.Hand.Where(c => c.IsMonster()).ToList();
            ClientCard temple = Bot.GetFieldSpellCard() ?? Bot.Hand.FirstOrDefault(c => c.IsCode(CardId.Temple));
            if (temple != null)
            {
                if (monsters.Count != 0 || !temple.IsCode(CardId.Temple) || DefaultSpellWillBeNegated(temple)) return false;
                Opening line = ObserveOpening(temple, recovery);
                return line.Temple && line.TempleTarget != 0 && line.CanReachAnkh(line.TempleTarget);
            }

            // A lone Golem can fetch Temple but cannot also pay its placement.
            // The added piece supplies the spare only for this prediction.
            if (_summonAttempts.Contains(CardId.Golem) || !InDeck(CardId.Temple)) return false;
            ClientCard golem;
            if (monsters.Count == 0)
                golem = Bot.GetSpells().FirstOrDefault(c => c.IsCode(CardId.Golem) && c.IsFaceup());
            else if (monsters.Count == 1 && monsters[0].IsCode(CardId.Golem)
                && !_golemPlacementUsed && LiveStarter(CardId.Golem))
                golem = monsters[0];
            else
                return false;
            return golem != null && !DefaultSpellWillBeNegated(golem)
                && !DefaultCheckWhetherSpellActivateWillBeNegated(golem)
                && ObserveOpening(golem, recovery).CanReachAnkh(CardId.Golem);
        }

        private bool FiresEffect()
        {
            if (Card.Location == CardLocation.Grave)
            {
                if (Bot.Hand.Count(c => c.IsCode(Pieces)) == 4) return true;
                // Wait to see our hand before choosing between Temple and a
                // shuffle, unless an opponent is about to remove this trap.
                if (Duel.Player != 0 && !Util.IsChainTarget(Card)) return false;
                return Bot.Graveyard.Concat(Bot.Banished).Any(c => c.IsCode(Pieces)
                    && (c.Location == CardLocation.Grave || c.IsFaceup())) || NeedPieceForTemple();
            }
            if (DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return false;
            if (Enemy.IsFieldEmpty()) return false;
            bool revival = Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Heart)
                && link.ActivateLocation == CardLocation.Grave && link.ActivateDescription == Util.GetStringId(CardId.Heart, 1));
            if (Util.IsChainTarget(Card))
            {
                // Sweeping the only monster targeting Fires would still lose
                // the trap and prevent Heart from sending that monster itself.
                return !revival || Enemy.GetFieldCount() != 1 || !Duel.CurrentChainInfo.Any(link =>
                    link.ActivatePlayer == 1 && link.ActivateLocation == CardLocation.MonsterZone
                    && link.Targets.Contains(Card) && Enemy.MonsterZone.Contains(link.RelatedCard));
            }
            // Both the revival and Impermanence need the monster to remain.
            if (revival || Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Imperm)))
                return false;
            if (Duel.Player == 0 || Duel.Phase >= DuelPhase.BattleStart) return true;
            List<ClientCard> monsters = Enemy.GetMonsters();
            if (monsters.Any(LivePhantom)) return true;
            // Destroying the field in Draw lets Shangri-Ira detach, survive
            // and rebuild in Standby. Catch the new monster in the same wipe.
            if (!_shangriStandbyUsed && (Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby)
                && Enemy.MonsterZone.Take(5).Any(c => c == null)
                && monsters.Any(c => c.IsFaceup() && c.IsCode(CardId.ShangriIra) && c.OverlayCount > 0
                    && !DefaultCheckWhetherCardIsNegated(c))
                && !DefaultOnBecomeTarget(Card)
                && !Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Exodia) && DefaultOnBecomeTarget(c)))
                return false;
            if (monsters.Count >= 3 || monsters.Any(c => c.IsFaceup() && (c.Attack >= 2500 || c.IsFloodgate())))
                return true;
            // One small disabled body and a second non-Tuner can wait for
            // another summon. Sweep a live pair or a Synchro setup immediately.
            return monsters.Count == 2 && (monsters.All(c => !c.IsFaceup() || !c.IsDisabled())
                || monsters.Any(c => c.IsFaceup() && c.IsTuner()));
        }

        private bool FragranceActive()
        {
            return Enemy.HasInSpellZone(_CardId.AntiSpellFragrance, true, true)
                || Bot.HasInSpellZone(_CardId.AntiSpellFragrance, true, true);
        }

        private bool SetDelayedAnkh()
        {
            // Fragrance still permits revealing Ankh for free summons first.
            // Reserve a lane before other Sets so it can resolve next turn.
            return FragranceActive() && !Bot.HasInSpellZone(CardId.Ankh) && CanPayTowardAnkh(0);
        }

        private bool SetBackupAnkh()
        {
            // A face-down response can stop the first activation. Under
            // Fragrance a fresh Set after that interruption would be too late.
            // Defensive Sets already had priority when two or more slots were free.
            return FragranceActive()
                && Bot.GetSpells().Count(c => c.IsFacedown() && c.IsCode(CardId.Ankh)) == 1
                && Enemy.GetSpells().Any(c => c.IsFacedown()) && CanPayTowardAnkh(0);
        }

        private bool WouldBlockDelayedTemple()
        {
            // Delayed Temple needs two slots and a monster still in hand.
            // Placing Maiden early can consume either resource.
            if (!FragranceActive() || Bot.HasInHandOrInSpellZone(CardId.Ankh)
                || Bot.HasInMonstersZone(CardId.Exodia, faceUp: true)) return false;
            bool lastMaterial = Card.IsMonster() && !Bot.Hand.Any(c => c != Card && c.IsMonster());
            if (!lastMaterial && Bot.GetSpellCountWithoutField() < 3) return false;
            ClientCard temple = Bot.GetFieldSpellCard() ?? Bot.Hand.FirstOrDefault(c => c.IsCode(CardId.Temple));
            if (temple == null || !temple.IsCode(CardId.Temple) || DefaultSpellWillBeNegated(temple)) return false;
            Opening line = ObserveOpening(temple);
            return line.Spare && line.Temple && line.TempleTarget != 0 && line.CanReachAnkh(line.TempleTarget);
        }

        private bool SetUnderFragrance()
        {
            // Only the dedicated first and backup checks may commit Ankh.
            if (Card.IsCode(CardId.Ankh)) return false;
            return FragranceActive() && (Card.IsCode(CardId.Temple) ? DefaultField() : !WouldBlockDelayedTemple());
        }

        private bool SetDefense()
        {
            return Bot.GetSpellCountWithoutField() < 4 && !Bot.HasInSpellZone(Card.Id) && !WouldBlockDelayedTemple();
        }

        // Offer-specific prompts. Never keep a queue of predicted Temple targets.
        public override bool OnSelectYesNo(int desc)
        {
            foreach (int id in Starters)
            {
                if (desc == Util.GetStringId(id, 2)) return true; // Reveal instead of paying.
                if (desc == Util.GetStringId(id, 3)) return DefaultCheckWhetherBotCanSearch();
            }
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int add = options.IndexOf(Util.GetStringId(CardId.Fires, 1));
            if (add >= 0)
            {
                // A missing piece in the GY makes both options legal. Complete
                // the hand now instead of shuffling away the winning name.
                int[] missing = Pieces.Where(id => !Bot.HasInHand(id)).ToArray();
                if (missing.Length == 1 && Bot.HasInGraveyard(missing[0]) || NeedPieceForTemple())
                    return add;
            }
            int recover = options.IndexOf(Util.GetStringId(CardId.Fires, 2));
            if (recover >= 0) return recover;
            int noTribute = options.IndexOf(Util.GetStringId(CardId.Gaia, 0));
            if (noTribute >= 0) return noTribute;
            return base.OnSelectOption(options);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.SpellZone)
            {
                for (int i = 0; i < 5; i++)
                    if ((available & (1 << i)) != 0 && !infiniteImpermanenceNegatedColumns.Contains(i))
                        return 1 << i;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        private int TempleHandPriority(ClientCard c)
        {
            if (c.IsCode(Starters) && LiveStarter(c.Id)) return 0;
            if (c.IsCode(CardId.Maiden) || Bot.Hand.Count(other => other.IsCode(c.Id)) > 1) return 1;
            if (c.IsCode(Pieces)) return 2;
            if (c.IsCode(CardId.Gaia) || c.IsCode(CardId.Heart) && !_heartUsed) return 5;
            return c.IsCode(Starters) ? 3 : 4;
        }

        private int TempleDeckPriority(ClientCard c)
        {
            if (!Bot.HasInHand(CardId.Ankh) && c.IsCode(CardId.Shield) && LiveStarter(CardId.Shield)) return 0;
            if (c.IsCode(Starters) && LiveStarter(c.Id) && !Bot.HasInHand(c.Id))
                return c.IsCode(CardId.Sengenjin) ? 1 : c.IsCode(CardId.Golem) ? 2 : 3;
            if (c.IsCode(CardId.Maiden) && !Bot.HasInSpellZone(CardId.Maiden)) return 4;
            if (c.IsCode(Starters) && LiveStarter(c.Id)) return 5;
            return 6;
        }

        private int SearchPriority(ClientCard c)
        {
            if (!Bot.HasInHand(CardId.Ankh))
            {
                if (c.IsCode(CardId.Heart) && !_heartUsed && !DefaultCheckWhetherCardIdIsNegated(CardId.Heart)) return 0;
                if (_shieldPlacementUsed && !BankShieldBehindGaia()
                    && !Bot.HasInHandOrInSpellZone(CardId.Temple) && !Bot.HasInHand(CardId.Golem))
                {
                    if (c.IsCode(CardId.Golem) && !_golemPlacementUsed && LiveStarter(CardId.Golem)) return 1;
                }
                else if (c.IsCode(CardId.Shield) && LiveStarter(CardId.Shield)) return 1;
            }
            if (c.IsCode(CardId.Gaia) && !Bot.HasInHandOrHasInMonstersZone(CardId.Gaia)) return 2;
            if (c.IsCode(CardId.Golem) && LiveStarter(CardId.Golem) && !Bot.HasInHand(CardId.Golem)) return 3;
            if (c.IsCode(CardId.Heart) && !_heartUsed && !Bot.HasInGraveyard(CardId.Heart)) return 4;
            if (c.IsCode(CardId.Shield) && !_shieldPlacementUsed && LiveStarter(CardId.Shield)) return 5;
            if (c.IsCode(CardId.Maiden) && !Bot.HasInHandOrInSpellZone(CardId.Maiden)) return 6;
            return 7;
        }

        private int GaiaCost(ClientCard c)
        {
            if (c.IsCode(CardId.Exodia)) return 6;
            if (PendingSummon(c)) return 5;
            if (c.IsDisabled()) return 0;
            if (c.IsCode(CardId.Shield)) return 1;
            if (c.Location == CardLocation.SpellZone) return 2;
            if (c.IsCode(CardId.Golem)) return 3;
            return 4;
        }

        private int EndPhaseSet()
        {
            // Only a face-up, enabled floodgate is evidence about the next
            // activation. If neither choice is clearly live, keep the usual order.
            var active = Enemy.GetSpells().Concat(Bot.GetSpells()).Where(c => c.IsFaceup() && !c.IsDisabled());
            bool order = active.Any(c => c.IsCode(_CardId.ImperialOrder));
            bool decree = active.Any(c => c.IsCode(_CardId.RoyalDecreel));
            if (order && !decree) return CardId.Fires;
            return Bot.HasInSpellZone(CardId.Fires) || NeedBlazeNextTurn(decree && !order) ? CardId.Blaze : CardId.Fires;
        }

        private bool NeedBlazeNextTurn(bool firesBlocked)
        {
            if (Duel.Player != 1 || Duel.Phase != DuelPhase.End || Bot.HasInHandOrInSpellZone(CardId.Blaze))
                return false;
            List<ClientCard> monsters = Bot.GetFaceupMonsters();
            var bosses = monsters.Where(c => c.IsCode(CardId.Exodia) && !c.IsDisabled()).ToList();
            int upkeep = 1000 * bosses.Count;
            int nextLife = Bot.LifePoints - upkeep;
            // With more than one Standby left, normally keep the sweep. If
            // Decree blocks it, Blaze can instead clear the opposing back row.
            if (nextLife <= 0 || nextLife > upkeep && !firesBlocked || bosses.All(_piercing.Contains)) return false;
            if (Enemy.IsFieldEmpty() && monsters.Where(c => c.IsAttack()).Sum(c => c.Attack)
                + nextLife * bosses.Count >= Enemy.LifePoints) return false;

            return CanEquipBlaze(null);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0 || max < 1) return base.OnSelectCard(cards, min, max, hint, cancelable);
            ClientCard active = Duel.GetCurrentChainCard();
            if (active != null && active.Controller == 0 && min == 1 && max == 1)
            {
                if (active.IsCode(CardId.Gaia) && hint == HintMsg.ToGrave)
                    return cards.OrderBy(GaiaCost).Take(1).ToList();
                if (active.IsCode(Starters) && hint == HintMsg.Confirm)
                    return cards.OrderByDescending(c => c.IsCode(CardId.Ankh)).Take(1).ToList();
            }

            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 0)
                return base.OnSelectCard(cards, min, max, hint, cancelable);
            if (link.IsActivateCode(CardId.Fires) && hint == HintMsg.ToDeck)
                return cards.Distinct().Take(max).ToList();
            if (min == 5 && max == 5 && (link.IsActivateCode(CardId.Ankh) && hint == HintMsg.Confirm
                || link.IsActivateCode(CardId.Exodia) && link.ActivateDescription == Util.GetStringId(CardId.Blaze, 1)))
                return cards.Where(c => c.IsCode(Pieces)).Distinct().Take(5).ToList();
            if (min != 1 || max != 1) return base.OnSelectCard(cards, min, max, hint, cancelable);

            if (link.IsActivateCode(CardId.Temple) && hint == HintMsg.ToField)
            {
                if (cards.All(c => c.Location == CardLocation.Hand))
                    return cards.OrderBy(TempleHandPriority).Take(1).ToList();
                if (cards.All(c => c.Location == CardLocation.Deck))
                    return cards.OrderBy(TempleDeckPriority).Take(1).ToList();
            }
            if (link.IsActivateCode(CardId.Sengenjin) && hint == HintMsg.AddToHand)
                return cards.OrderBy(SearchPriority).Take(1).ToList();
            if (link.IsActivateCode(CardId.Ankh) && hint == HintMsg.SpSummon)
                return cards.OrderByDescending(c => c.IsCode(CardId.Exodia)).Take(1).ToList();
            if (link.IsActivateCode(CardId.Exodia) && hint == HintMsg.Set)
            {
                int preferred = EndPhaseSet();
                return cards.OrderByDescending(c => c.IsCode(preferred)).Take(1).ToList();
            }
            if (link.IsActivateCode(CardId.Blaze) && hint == HintMsg.Faceup)
            {
                _blazeTarget = cards.Where(c => c.Controller == 0 && !_piercing.Contains(c))
                    .OrderByDescending(c => c.IsAttack() && !c.IsDisabled()).ThenByDescending(c => !c.IsDisabled())
                    .ThenByDescending(c => c.Attack).FirstOrDefault();
                if (_blazeTarget == null)
                    return cancelable ? new List<ClientCard>() : base.OnSelectCard(cards, min, max, hint, cancelable);
                return new[] { _blazeTarget };
            }
            if (link.IsActivateCode(CardId.Fires) && hint == HintMsg.AddToHand)
                return cards.OrderByDescending(c => c.Location == CardLocation.Grave).Take(1).ToList();
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        // Incarnate and Obliterate!!! Blaze. The granted ignition is activated
        // by the monster, with the spell's string ID. It leaves that same
        // monster's effects available during damage calculation.
        private bool ExodiaEffect()
        {
            if (Card.Location != CardLocation.MonsterZone || DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Blaze, 1))
                return ReadyToBattle() && WorthEquipping(Card);
            if (ActivateDescription == Util.GetStringId(CardId.Exodia, 0)) return true;
            if (ActivateDescription == Util.GetStringId(CardId.Exodia, 1)) return Duel.LastChainPlayer == 1;
            if (ActivateDescription == Util.GetStringId(CardId.Exodia, 2)) return true;
            if (ActivateDescription == Util.GetStringId(CardId.Exodia, 3)) return true;
            if (ActivateDescription > 0) return false;
            if (Duel.GetCurrentChainCard() != null) return Duel.LastChainPlayer == 1;
            return Duel.Phase == DuelPhase.End || Duel.Phase == DuelPhase.DamageCal && Bot.BattlingMonster == Card;
        }

        private bool ReadyToBattle()
        {
            return Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && Duel.Turn > 1 && Bot.HasAttackingMonster();
        }

        private bool ActivateSetBlaze()
        {
            // Prefer a legal Set copy before the granted effect wipes it out.
            return Card.Location == CardLocation.SpellZone && ActivateBlaze();
        }

        private bool ActivateBlaze()
        {
            if (!ReadyToBattle() || DefaultCheckWhetherSpellActivateWillBeNegated(Card)) return false;
            // The grant is chosen at resolution, potentially on either side.
            // Let the first copy resolve before checking for another unmarked
            // Incarnate or retrying after a negate in a new window.
            if (Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Blaze)))
                return false;
            // Heart's search may supply a second Ankh for direct lethal.
            // Reassess after either link resolves, unless Blaze is threatened.
            if (!Util.IsChainTarget(Card) && Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0
                && (link.IsActivateCode(CardId.Ankh) || link.IsActivateCode(CardId.Heart)
                    && link.ActivateDescription == Util.GetStringId(CardId.Heart, 0))))
                return false;
            // A fast window can follow the search before the next idle menu.
            // Its timing mask can be zero. At idle (-1) the real offers decide.
            if (CurrentTiming != -1 && Duel.CurrentChainInfo.Count == 0 && !_ankhLock
                && Bot.HasInHand(CardId.Ankh) && !FragranceActive()
                && !DefaultCheckAllAvailableSpellColumnNegated() && CanPayTowardAnkh(0))
                return false;
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Exodia) && c.IsAttack() && !_piercing.Contains(c)
                && !DefaultCheckWhetherCardIsNegated(c)
                && (Enemy.HasDefendingMonster() || WorthEquipping(c) && CanEquipBlaze(Card)));
        }

        private bool CanUseBlazeBeforeTemple()
        {
            // Placing a limb removes it from Blaze's equip pool. Even a spare
            // monster is wasted if the wipe already has fuel on this menu.
            MainPhase menu = Duel.MainPhase;
            if (!ReadyToBattle() || !menu.CanBattlePhase) return false;
            foreach (ClientCard boss in Bot.GetFaceupMonsters())
            {
                if (!boss.IsCode(CardId.Exodia) || boss.Attacked || DefaultCheckWhetherCardIsNegated(boss)
                    || !WorthEquipping(boss)) continue;
                if (_piercing.Contains(boss))
                {
                    if (CanEquipBlaze(null, menu.SpellSetableCards)) return true;
                }
                else if (menu.ActivableCards.Any(c => c.IsCode(CardId.Blaze) && !DefaultSpellWillBeNegated(c)
                    && !DefaultCheckWhetherSpellActivateWillBeNegated(c) && CanEquipBlaze(c, menu.SpellSetableCards)))
                    return true;
            }
            return false;
        }

        private bool CanEquipBlaze(ClientCard source, IList<ClientCard> setOffers = null)
        {
            // The Quick-Play Spell is gone by the time its granted ignition is
            // offered. Only slots 0-4 count, and all pieces must be in hand/deck.
            return (Enemy.GetSpellCountWithoutField() > 0 || Bot.SpellZone.Take(5).Any(c => c != null && c != source)
                    || (setOffers ?? Bot.Hand).Any(c => c != source && IsBlazeFuel(c)))
                && Pieces.All(id => Bot.HasInHand(id) || Bot.DeckTrackingActive && Bot.HasInDeck(id));
        }

        private bool IsBlazeFuel(ClientCard card)
        {
            return (card.IsTrap() || card.IsSpell() && !card.HasType(CardType.Field))
                && (!card.IsCode(CardId.Ankh) || Bot.Hand.Count(c => c.IsCode(CardId.Ankh)) > 1);
        }

        private bool WorthEquipping(ClientCard monster)
        {
            if (!monster.IsAttack() || monster.IsDisabled()) return false;
            if (Enemy.GetSpellCountWithoutField() > 0) return true;
            // Only rely on combined attacks into an empty field. A live back
            // row can still make clearing it worth the LP and equip cost.
            if (Enemy.IsFieldEmpty())
                return Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked)
                    .Sum(c => ProjectedAttack(c)) < Enemy.LifePoints;
            if (Enemy.GetMonsterCount() == 0) return ProjectedAttack(monster) < Enemy.LifePoints;
            return !Enemy.GetFaceupMonsters().Any(c => ProjectedAttack(monster, c) - GetBattleTargetPower(c) >= Enemy.LifePoints);
        }

        private bool SetBlazeFuel()
        {
            if (!ReadyToBattle() || Bot.GetSpellCountWithoutField() + Enemy.GetSpellCountWithoutField() != 0
                || !Bot.GetMonsters().Any(c => _piercing.Contains(c) && WorthEquipping(c))) return false;
            return IsBlazeFuel(Card) && CanEquipBlaze(null);
        }

        private bool RepositionExodia()
        {
            return Card.IsDefense() && !Card.IsDisabled() && Duel.Phase == DuelPhase.Main1;
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == CardId.Shield || cardId == CardId.Maiden || cardId == CardId.Golem && Duel.Turn == 1)
                && positions.Contains(CardPosition.FaceUpDefence)) return CardPosition.FaceUpDefence;
            if ((cardId == CardId.Exodia || cardId == CardId.Sengenjin || cardId == CardId.Golem || cardId == CardId.Heart)
                && positions.Contains(CardPosition.FaceUpAttack)) return CardPosition.FaceUpAttack;
            return base.OnSelectPosition(cardId, positions);
        }

        private int ProjectedAttack(ClientCard attacker, ClientCard defender = null)
        {
            if (defender != null && defender.IsMonsterHasPreventActivationEffectInBattle())
                return attacker.GetAttackPower();
            // A placement alone doesn't spend Cross. Until it has paid for
            // a negate, rely only on ATK Incarnate already has.
            return attacker.GetAttackPower() + (attacker.IsCode(CardId.Exodia) && !_boosted.Contains(attacker)
                && !DefaultCheckWhetherCardIsNegated(attacker) && !CrossCanNegate() ? Bot.LifePoints : 0);
        }

        public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
        {
            if (!base.OnPreBattleBetween(attacker, defender)) return false;
            if (attacker.IsCode(CardId.Exodia))
                attacker.RealPower = ProjectedAttack(attacker, defender);
            return true;
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            // OnBattle has first choice of lethal attacks. On a normal attack
            // or replay, prefer removing a threat to merely stripping material.
            if (attacker.IsCode(CardId.Exodia) && defenders.Any(ProtectedShangriIra))
            {
                var targets = defenders.Where(c => c.IsFaceup() && c.IsAttack() && !c.IsMonsterInvincible())
                    .OrderByDescending(c => c.IsCode(CardId.Unicorn) && !DefaultCheckWhetherCardIsNegated(c));
                foreach (ClientCard target in targets)
                {
                    attacker.RealPower = attacker.GetAttackPower();
                    target.RealPower = GetBattleTargetPower(target);
                    if (OnPreBattleBetween(attacker, target) && attacker.RealPower > target.RealPower)
                        return AI.Attack(attacker, target);
                }
            }
            return base.OnSelectAttackTarget(attacker, defenders);
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            foreach (ClientCard attacker in attackers.Where(c => c.IsCode(CardId.Exodia)))
            {
                if (defenders.Count == 0 && attacker.CanDirectAttack && ProjectedAttack(attacker) >= Enemy.LifePoints)
                    return AI.Attack(attacker, null);
                foreach (ClientCard target in defenders.Where(c => c.IsFaceup() && (c.IsAttack() || _piercing.Contains(attacker))))
                {
                    attacker.RealPower = attacker.GetAttackPower();
                    target.RealPower = GetBattleTargetPower(target);
                    if (OnPreBattleBetween(attacker, target) && attacker.RealPower - target.RealPower >= Enemy.LifePoints)
                        return AI.Attack(attacker, target);
                }
            }
            if (defenders.Count == 1 && CanClearDefense(defenders[0]))
            {
                ClientCard target = defenders[0];
                int total = attackers.Sum(c => ProjectedAttack(c));
                foreach (ClientCard attacker in attackers.OrderBy(c => ProjectedAttack(c)))
                {
                    if (total - ProjectedAttack(attacker) < Enemy.LifePoints) break;
                    attacker.RealPower = attacker.GetAttackPower();
                    target.RealPower = GetBattleTargetPower(target);
                    if (OnPreBattleBetween(attacker, target) && attacker.RealPower > target.RealPower)
                        return AI.Attack(attacker, target);
                }
            }
            return base.OnBattle(attackers, defenders);
        }
    }
}
