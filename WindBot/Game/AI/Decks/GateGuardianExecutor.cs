using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("GateGuardian", "AI_GateGuardian", "NotFinished")]
    public class GateGuardianExecutor : DefaultExecutor
    {
        public class CardId
        {
            // Monsters
            public const int Tank = 35026117; // Labyrinth Heavy Tank
            public const int Ghoul = 62411811; // Shadow Ghoul of the Labyrinth
            public const int Prisma = 89312388; // Elemental HERO Prisma
            public const int Sanga = 25955164; // Sanga of the Thunder
            public const int Kazejin = 62340868; // Kazejin
            public const int Suijin = 98434877; // Suijin
            public const int DarkGuardian = 26746975; // Dark Guardian
            public const int Ash = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Wall = 34771947; // Labyrinth Wall Shadow
            public const int Deployment = 6498706; // Fusion Deployment
            public const int HeroLives = 8949584; // A Hero Lives
            public const int Pot = 55144522; // Pot of Greed
            public const int Foolish = 81439173; // Foolish Burial
            public const int DarkElement = 53194323; // Dark Element
            public const int DoubleAttack = 60176682; // Double Attack! Wind and Thunder!!
            public const int Riryoku = 96661780; // Riryoku Guardian
            public const int Called = 24224830; // Called by the Grave

            // Trap Cards
            public const int Prey = 33055499; // Prey of the Jirai Gumo
            public const int Imperm = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Combined = 8505920; // Gate Guardians Combined
            public const int WindWater = 61398234; // Gate Guardian of Wind and Water
            public const int ThunderWind = 34904525; // Gate Guardian of Thunder and Wind
            public const int WaterThunder = 97783338; // Gate Guardian of Water and Thunder

            // Other card references
            public const int OriginalGuardian = 25833572; // Gate Guardian
            public const int FeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Goods = 35726888; // Foolish Burial Goods
            public const int SevenStars = 45725480; // Sacred Sword of Seven Stars
            public const int Sarcophagus = 75500286; // Gold Sarcophagus
            public const int Reborn = 83764718; // Monster Reborn
            public const int Qixing = 47710198; // Swordsoul Sinister Sovereign - Qixing Longyuan
            public const int Chengying = 96633955; // Swordsoul Supreme Sovereign - Chengying
            public const int Chixiao = 69248256; // Swordsoul Grandmaster - Chixiao
            public const int Necrovalley = 47355498; // Necrovalley
            public const int MoYe = 20001443; // Swordsoul of Mo Ye
            public const int Baxia = 83755611; // Baxia, Brightness of the Yang Zing
            public const int GravityBind = 85742772; // Gravity Bind
            public const int Mirrorjade = 44146295; // Mirrorjade the Iceblade Dragon
            public const int CrimsonGaia = 98173209; // Crimson Gaia
            public const int RedRisingDragon = 66141736; // Red Rising Dragon
            public const int ScarredDragon = 87451661; // Scarred Dragon Archfiend
            public const int Scheiren = 572850; // Tearlaments Scheiren
            public const int Havnis = 37961969; // Tearlaments Havnis
            public const int Merrli = 74078255; // Tearlaments Merrli
            public const int Keldo = 63542003; // Keldo the Sacred Protector
            public const int Mudora = 99937011; // Mudora the Sword Oracle
        }

        private static readonly int[] Pieces = { CardId.Kazejin, CardId.Suijin, CardId.Sanga };
        private static readonly int[] Guardians = { CardId.Combined, CardId.WindWater, CardId.ThunderWind,
            CardId.WaterThunder, CardId.OriginalGuardian, CardId.DarkGuardian };

        // Contact Fusion and Dark Guardian are non-chain procedures. Their material
        // prompts may span several SelectUnselect messages before the first move.
        private int _procedure;
        private int _heroAttempts;
        private bool _thunderSearchUsed;
        private bool _qixingMonsterUsed;
        private bool _qixingSpellUsed;
        private bool _chixiaoUsed;
        private ClientCard _spentMirrorjade;
        private int _mirrorjadeSpentThrough;

        public GateGuardianExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Combined, GuardianEffect);
            AddExecutor(ExecutorType.Activate, CardId.WindWater, GuardianEffect);
            AddExecutor(ExecutorType.Activate, CardId.Called, StopMirrorjadeWipe);
            AddExecutor(ExecutorType.Activate, CardId.Called, StopScarredDragon);
            AddExecutor(ExecutorType.Activate, CardId.Called, StopTearFusion);
            AddExecutor(ExecutorType.Activate, CardId.Called, StopRedRising);
            AddExecutor(ExecutorType.Activate, CardId.Called, DefaultCalledByTheGrave);
            AddExecutor(ExecutorType.Activate, CardId.Imperm, ProtectGuardian);
            AddExecutor(ExecutorType.Activate, CardId.Ash, DefaultAshBlossomAndJoyousSpring);
            AddExecutor(ExecutorType.Activate, CardId.Imperm, Impermanence);
            AddExecutor(ExecutorType.Activate, CardId.WaterThunder, GuardianEffect);
            AddExecutor(ExecutorType.Activate, CardId.ThunderWind, GuardianEffect);
            AddExecutor(ExecutorType.Activate, CardId.Kazejin, Live);
            AddExecutor(ExecutorType.Activate, CardId.Suijin, Live);
            AddExecutor(ExecutorType.Activate, CardId.Sanga, Live);
            AddExecutor(ExecutorType.Activate, CardId.FeatherDuster, () => Enemy.GetSpellCount() > 0);
            AddExecutor(ExecutorType.Activate, CardId.Pot, () => Bot.Deck.Count >= 2 && DefaultCheckWhetherBotCanDraw());

            // A Hero Lives needs the empty board. With a second Prisma, two
            // different names remain on field after Combined uses both GY costs.
            AddExecutor(ExecutorType.Activate, CardId.Deployment, DeploymentBeforeHero);
            AddExecutor(ExecutorType.Activate, CardId.HeroLives, HeroLives);
            AddExecutor(ExecutorType.Activate, CardId.Prisma, () => Live() || Observe().All != Trio);
            AddExecutor(ExecutorType.Summon, CardId.Prisma, PrismaBeforeWall);
            AddExecutor(ExecutorType.Activate, CardId.Ghoul, GhoulEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Combined, CombinedBeforeWall);
            AddExecutor(ExecutorType.Activate, CardId.Foolish, FoolishBeforeWall);
            AddExecutor(ExecutorType.Summon, CardId.Tank, FieldStarterBeforeWall);
            AddExecutor(ExecutorType.Activate, CardId.Tank, FieldStarterBeforeWall);
            AddExecutor(ExecutorType.Activate, CardId.Deployment, FieldStarterBeforeWall);
            AddExecutor(ExecutorType.Activate, CardId.Wall, () => Card.Location == CardLocation.SpellZone
                && Card.IsFaceup() && Live() && Bot.LifePoints > QixingDamage(false));
            AddExecutor(ExecutorType.Activate, CardId.Wall, PlayWall);
            AddExecutor(ExecutorType.Summon, CardId.Prisma, PrismaAfterLostWall);
            AddExecutor(ExecutorType.Summon, CardId.Tank, () => Bot.MonsterZone.Take(5).Any(c => c == null));
            AddExecutor(ExecutorType.Activate, CardId.Tank, Live);
            AddExecutor(ExecutorType.MonsterSet, CardId.Prisma, SetStrandedPrisma);
            AddExecutor(ExecutorType.Summon, CardId.Prisma);
            AddExecutor(ExecutorType.Activate, CardId.Deployment, () => Bot.LifePoints > QixingDamage(true));

            // Resolve starters before choosing a mill or committing to a pair.
            // Each action considers only the current offer and observed zones.
            AddExecutor(ExecutorType.Activate, CardId.Reborn, () =>
                DefaultMonsterReborn(new[] { CardId.Prisma, CardId.Tank, CardId.Sanga, CardId.Kazejin, CardId.Suijin }));
            AddExecutor(ExecutorType.Activate, CardId.Goods, () => DefaultCheckWhetherBotCanSearch()
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Deck)
                && Bot.HasInDeck(CardId.Prey, CardId.DoubleAttack, CardId.Riryoku));
            AddExecutor(ExecutorType.Activate, CardId.DoubleAttack, DoubleAttackEffect);
            AddExecutor(ExecutorType.Activate, CardId.Prey, PreyEffect);
            AddExecutor(ExecutorType.Activate, CardId.DarkElement, () => Card.Location == CardLocation.Grave && Recover());
            AddExecutor(ExecutorType.Activate, CardId.Riryoku, () => Card.Location == CardLocation.Grave && Recover());
            AddExecutor(ExecutorType.Activate, CardId.Foolish, Foolish);
            AddExecutor(ExecutorType.SpSummon, CardId.ThunderWind, () => CanFinish() && StartProcedure());
            AddExecutor(ExecutorType.SpSummon, CardId.WindWater, WindWaterBeforeSecondCombined);
            AddExecutor(ExecutorType.SpSummon, CardId.Combined, StartProcedure);
            AddExecutor(ExecutorType.Activate, CardId.DarkElement, () => Card.Location != CardLocation.Grave);
            AddExecutor(ExecutorType.SpSummon, CardId.WaterThunder, () => NeedAttackReduction() && StartProcedure());
            AddExecutor(ExecutorType.SpSummon, CardId.WindWater, StartProcedure);
            AddExecutor(ExecutorType.SpSummon, CardId.ThunderWind, StartProcedure);
            AddExecutor(ExecutorType.SpSummon, CardId.WaterThunder, StartProcedure);
            AddExecutor(ExecutorType.SpSummon, CardId.DarkGuardian, StartProcedure);
            AddExecutor(ExecutorType.SpSummon, CardId.OriginalGuardian, StartProcedure);
            AddExecutor(ExecutorType.Activate, CardId.Riryoku, () => Card.Location != CardLocation.Grave
                && Bot.LifePoints < Enemy.LifePoints && Bot.GetFaceupMonsters().Any(c => c.IsCode(Guardians)));
            AddExecutor(ExecutorType.Activate, CardId.SevenStars, () => Bot.Deck.Count >= 2
                && DefaultCheckWhetherBotCanDraw() && Bot.Hand.Any(c => c.IsCode(Pieces)));
            AddExecutor(ExecutorType.Activate, CardId.Sarcophagus, () => Bot.HasInDeck(Pieces));
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
            AddExecutor(ExecutorType.SpellSet, CardId.Prey, () => DefaultSpellSet()
                && Enumerable.Range(0, 5).Any(i => Bot.MonsterZone[i] == null && Bot.SpellZone[i] == null));
            AddExecutor(ExecutorType.SpellSet, CardId.Imperm, DefaultSpellSet);
            AddExecutor(ExecutorType.SpellSet, CardId.DoubleAttack, DefaultSpellSet);
            AddExecutor(ExecutorType.SpellSet, CardId.Called, DefaultSpellSet);
        }

        private bool Live()
        {
            return !DefaultCheckWhetherCardIsNegated(Card);
        }

        private bool StartProcedure()
        {
            _procedure = Card.Id;
            return true;
        }

        public override void OnSpSummoning()
        {
            _procedure = 0;
            base.OnSpSummoning();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            // These are attempts, even if the opponent later negates the link.
            // LP and cards are read from the actual duel after resolution.
            if (player == 0 && card != null)
            {
                if (card.IsCode(CardId.HeroLives)) _heroAttempts++;
                if (card.IsCode(CardId.ThunderWind) && card.Location == CardLocation.MonsterZone)
                    _thunderSearchUsed = true;
            }
            base.OnChaining(player, card);
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || link.ActivatePlayer != 1 || link.ActivateLocation != CardLocation.MonsterZone) return;
            // Only the same face-up Mirrorjade is locked out. Negating the
            // banish spends its turn use but prevents the next-turn restriction.
            if (link.IsActivateCode(CardId.Mirrorjade) && link.ActivateDescription == Util.GetStringId(CardId.Mirrorjade, 0)
                && link.RelatedCard.Location == CardLocation.MonsterZone && link.RelatedCard.IsFaceup())
            {
                _spentMirrorjade = link.RelatedCard;
                _mirrorjadeSpentThrough = Duel.Turn + (Duel.IsCurrentSolvingChainNegated() ? 0 : 1);
            }
            // Chixiao's search and negate share a single use.
            if (link.IsActivateCode(CardId.Chixiao)) _chixiaoUsed = true;
            // The two banishes have separate limits. Each is spent even if
            // negated or Qixing left the field. The draw spends neither.
            if (link.IsActivateCode(CardId.Qixing))
            {
                if (link.ActivateDescription == Util.GetStringId(CardId.Qixing, 1)) _qixingMonsterUsed = true;
                if (link.ActivateDescription == Util.GetStringId(CardId.Qixing, 2)) _qixingSpellUsed = true;
            }
        }

        public override void OnNewTurn()
        {
            _procedure = 0;
            _heroAttempts = 0;
            _thunderSearchUsed = false;
            _qixingMonsterUsed = false;
            _qixingSpellUsed = false;
            _chixiaoUsed = false;
            if (Duel.Turn > _mirrorjadeSpentThrough || Duel.Turn == 1) _spentMirrorjade = null;
            base.OnNewTurn();
        }

        public override void OnNewPhase()
        {
            _procedure = 0;
            base.OnNewPhase();
        }

        public override void OnChainEnd()
        {
            _procedure = 0;
            base.OnChainEnd();
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            _procedure = 0;
            if (card == _spentMirrorjade && previousLocation == (int)CardLocation.MonsterZone
                && currentLocation != (int)CardLocation.MonsterZone) _spentMirrorjade = null;
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
        }

        // The entire choice space is three names. Score each offered one-step
        // transition directly, with no search queue or predicted state retained.
        private const int Wind = 1, Water = 2, Thunder = 4, Trio = Wind | Water | Thunder;

        private static int NameBit(int code)
        {
            if (code == CardId.Kazejin) return Wind;
            if (code == CardId.Suijin) return Water;
            if (code == CardId.Sanga) return Thunder;
            return 0;
        }

        private struct Materials
        {
            public int Field;
            public int Reserve;
            public int DuplicateReserve;
            public int Removed;
            public int All { get { return Field | Reserve; } }

            public int Score(int name, bool onField, bool reserve, bool takeHand, bool finisher, bool reduceAttack,
                int finishingStarts)
            {
                int nextField = Field | (onField ? name : 0);
                // A placement spends only the offered hand copy. Another copy
                // in hand or grave still pays for Combined, saving the field pair.
                int nextReserve = takeHand && (DuplicateReserve & name) == 0 ? Reserve & ~name : Reserve;
                if (reserve) nextReserve |= name;
                int all = nextField | nextReserve;
                int score = all == Trio ? 1000 : (All & name) == 0 ? 300 : 0;
                // What can stay on field when Combined uses one of each name?
                int spare = nextField & nextReserve;
                if ((spare & (Wind | Water)) == (Wind | Water)) score += 200;
                if ((spare & name) != 0 && ((Field & Reserve) & name) == 0) score += 60;
                // A held name can pay for Combined, but Thunder and Wind needs
                // both names on field. Put a second copy there for a live kill.
                if (finisher && onField)
                {
                    if ((nextField & (Wind | Thunder)) == (Wind | Thunder)) score += 2000;
                    else if ((Field & (Wind | Thunder)) == 0)
                    {
                        if ((finishingStarts & name) != 0) score += 1300;
                        if (name == Wind) score += 400;
                    }
                }
                if (reduceAttack)
                {
                    if ((nextField & (Water | Thunder)) == (Water | Thunder)) score += 150;
                    if ((nextField & Water) != 0) score += 10;
                }
                if ((nextField & (Wind | Water)) == (Wind | Water)) score += 40;
                if ((Field & name) == 0 && onField) score += 20;
                return score + (name == Wind ? 3 : name == Water ? 2 : 1);
            }
        }

        private Materials Observe()
        {
            var state = new Materials();
            foreach (ClientCard c in Bot.GetFaceupMonsters().Concat(Bot.GetSpells().Where(c => c.IsFaceup())))
                state.Field |= NameBit(c.CurrentCode);
            foreach (ClientCard c in Bot.Graveyard.Concat(Bot.Hand))
            {
                int name = NameBit(c.CurrentCode);
                state.DuplicateReserve |= state.Reserve & name;
                state.Reserve |= name;
            }
            foreach (ClientCard c in Bot.Banished.Where(c => c.IsFaceup()))
                state.Removed |= NameBit(c.CurrentCode);
            return state;
        }

        private bool WallOffered()
        {
            return Bot.GetSpellCountWithoutField() < 5 && Duel.MainPhase.ActivableCards.Any(c =>
                c.Controller == 0 && c.IsCode(CardId.Wall) && !DefaultSpellWillBeNegated(c));
        }

        private bool EnemyHasSetBackrow()
        {
            return Enemy.SpellZone.Take(5).Any(c => c != null && c.IsFacedown());
        }

        private bool NeedsWallProtection()
        {
            return EnemyHasSetBackrow()
                && WallOffered() && !Bot.HasInSpellZone(CardId.Wall, true, true)
                && !Bot.HasInMonstersZone(CardId.Combined, true, faceUp: true)
                && !Enemy.HasInSpellZone(_CardId.SkillDrain, true, true) && !Bot.HasInSpellZone(_CardId.SkillDrain, true, true)
                && (_qixingMonsterUsed || !QixingActive()) && !CanFinish();
        }

        private bool CombinedBeforeWall()
        {
            if (Card.Controller != 0 || Card.Location != CardLocation.Extra || Card.IsDisabled() || !Live()
                || !NeedsWallProtection()) return false;
            Materials state = Observe();
            if (state.Reserve == Trio) return StartProcedure();
            // A single placed or summoned piece can complete the two reserves.
            // Keep field pairs intact and leave Tank's removal line available.
            return Enemy.GetMonsterCount() == 0 && state.Field == (Trio & ~state.Reserve)
                && Pieces.Any(id => NameBit(id) == state.Field
                    && (Bot.HasInSpellZone(id, false, true) || Bot.HasInMonstersZone(id, faceUp: true)))
                && StartProcedure();
        }

        private bool WindWaterBeforeSecondCombined()
        {
            // Copies of Combined share their three targeting negates. On the
            // opening turn add two spell/trap negates and keep the third name.
            if (Duel.Player != 0 || Duel.Turn != 1 || Duel.Phase != DuelPhase.Main1
                || Card.Controller != 0 || Card.Location != CardLocation.Extra || Card.IsDisabled() || !Live()
                || !CanBanish() || Bot.HasInSpellZone(_CardId.SkillDrain, true, true)
                || Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)
                || Bot.HasInMonstersZone(CardId.WindWater, faceUp: true)
                || !Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Combined) && !DefaultCheckWhetherCardIsNegated(c)))
                return false;
            return (Observe().Field & (Wind | Water)) == (Wind | Water)
                && Duel.MainPhase.SpecialSummonableCards.Any(c => c.Controller == 0
                    && c.Location == CardLocation.Extra && c.IsCode(CardId.Combined))
                && StartProcedure();
        }

        private bool CanPrepareCombined()
        {
            return NeedsWallProtection() && Bot.HasInExtra(CardId.Combined) && CanBanish()
                && Util.GetBotAvailZonesFromExtraDeck(CardType.Fusion) != 0
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Combined)
                && !Bot.HasInSpellZone(CardId.Necrovalley, true, true) && !Enemy.HasInSpellZone(CardId.Necrovalley, true, true);
        }

        private bool FoolishBeforeWall()
        {
            // Supply a missing reserve name before exposing Wall. If the
            // send fails, the next menu still decides from the actual zones.
            if (!CanPrepareCombined() || CanSendDarkGuardian()
                || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)) return false;
            Materials state = Observe();
            int missing = Trio & ~state.Reserve;
            return state.Field == 0 && Pieces.Any(id => NameBit(id) == missing && Bot.HasInDeck(id));
        }

        private bool FieldStarterBeforeWall()
        {
            // With no opposing monster, Tank gives up no removal. Deployment
            // can also supply the missing name, but cannot retrieve a banished
            // copy. Recheck each offer after a negation or removal.
            if (Enemy.GetMonsterCount() != 0 || !Live() || !CanPrepareCombined()
                || Card.Location == CardLocation.Hand && !Bot.MonsterZone.Take(5).Any(c => c == null)) return false;
            Materials state = Observe();
            int missing = Trio & ~state.Reserve;
            return state.Field == 0 && Pieces.Any(id => NameBit(id) == missing
                && (Bot.HasInDeck(id) || Card.IsCode(CardId.Tank) && (state.Removed & missing) != 0));
        }

        private bool PrismaBeforeWall()
        {
            if (!Bot.HasInDeck(Pieces) || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck))
                return false;
            if (Enemy.GetMonsterCount() > 0 && Duel.MainPhase.SummonableCards.Any(c => c.IsCode(CardId.Tank)))
                return false;
            if (Bot.HasInMonstersZone(CardId.Prisma)) return true;
            // With two reserves, send the missing name before choosing Wall's
            // piece. Combined can then leave both field names for another Fusion.
            int reserve = Observe().Reserve;
            return Pieces.Count(id => (reserve & NameBit(id)) != 0) >= 2 && WallOffered();
        }

        private bool PrismaAfterLostWall()
        {
            // Without Wall, Tank cannot destroy a monster. Prisma pays a
            // missing name before the opponent can negate its effect. That
            // payment can finish Combined alone or alongside Foolish Burial.
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || Enemy.GetMonsterCount() == 0
                || !EnemyHasSetBackrow() || !Bot.HasInGraveyard(CardId.Wall) || Bot.HasInHandOrInSpellZone(CardId.Wall)
                || Bot.GetMonsterCount() != 0 || Duel.MainPhase.SpecialSummonableCards.Count != 0
                || !Duel.MainPhase.SummonableCards.Any(c => c.Controller == 0 && c.IsCode(CardId.Tank))
                || Duel.MainPhase.ActivableCards.Any(c => c.Controller == 0 && c.IsCode(CardId.Deployment))) return false;
            if (!Bot.HasInExtra(CardId.Combined) || !CanBanish() || QixingActive() || CanSendDarkGuardian()
                || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)
                || DefaultCheckWhetherCardIdIsNegated(CardId.Combined)
                || Bot.HasInSpellZone(_CardId.SkillDrain, true, true) || Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)
                || Bot.HasInSpellZone(CardId.Necrovalley, true, true) || Enemy.HasInSpellZone(CardId.Necrovalley, true, true))
                return false;
            Materials state = Observe();
            if (state.Field != 0) return false;
            bool burial = Duel.MainPhase.ActivableCards.Any(c => c.Controller == 0 && c.IsCode(CardId.Foolish)
                && !DefaultSpellWillBeNegated(c));
            int held = Bot.Hand.Count(c => c.IsCode(Pieces));
            if (burial) return !CanFinish() && held == 1
                && Pieces.Count(id => (state.Reserve & NameBit(id)) == 0 && Bot.HasInDeck(id)) == 2;
            // A weak defender alone cannot enable Thunder and Wind. Both
            // pieces are in hand and the normal summon supplies just one body.
            return held == 2 && state.DuplicateReserve == 0
                && Pieces.Any(id => NameBit(id) == (Trio & ~state.Reserve) && Bot.HasInDeck(id));
        }

        private bool SetStrandedPrisma()
        {
            if (Duel.Player != 0 || Duel.Turn <= 1 || Bot.GetMonsterCount() != 0 || Card.Data == null
                || !Duel.MainPhase.SummonableCards.Contains(Card) || Duel.MainPhase.SpecialSummonableCards.Count != 0
                || Enemy.HasInMonstersZone(_CardId.BlueEyesChaosMAXDragon, true, faceUp: true)) return false;
            // Prisma's copied name and the paid card in the grave are the
            // same name. Neither completes a Fusion without more material.
            Materials state = Observe();
            if (state.Field != 0 || Pieces.Count(id => (state.Reserve & NameBit(id)) != 0) >= 2) return false;
            if (Duel.MainPhase.ActivableCards.Any(c => c.Controller == 0 && !c.IsCode(CardId.Called, CardId.Imperm)
                && (!c.IsCode(CardId.HeroLives) || (Bot.LifePoints + 1) / 2 > QixingDamage(true) && HeroHasFollowUp())))
                return false;
            // Compare visible ordinary attacks. Even the weakest attacker
            // would clear Prisma, so it blocks at least that much when set.
            var attackers = Enemy.GetFaceupMonsters().Where(c => c.IsAttack()).ToList();
            if (attackers.Count == 0 || attackers.Count != Enemy.GetMonsterCount()) return false;
            int weakest = attackers.Min(c => c.Attack);
            int total = attackers.Sum(c => c.Attack);
            return weakest > Card.Data.Attack && total - Card.Data.Attack >= Bot.LifePoints
                && total - weakest < Bot.LifePoints;
        }

        private int PrismaFinishingStarts(Materials state)
        {
            // Only divert a cost from the third name when another offered action
            // can supply the complementary field piece. Recheck after resolution.
            ClientCard prisma = Duel.GetCurrentChainCard();
            if (prisma == null || DefaultCheckWhetherCardIsNegated(prisma) || !Bot.HasInExtra(CardId.ThunderWind)
                || !Duel.MainPhase.CanBattlePhase || (state.Field & (Wind | Thunder)) != 0)
                return 0;
            bool wall = WallOffered();
            bool deployment = Duel.MainPhase.ActivableCards.Any(c => c.Controller == 0
                && c.IsCode(CardId.Deployment) && !DefaultSpellWillBeNegated(c));
            int starts = 0;
            if (wall || deployment)
            {
                if (Bot.HasInHand(CardId.Sanga) || Bot.HasInDeck(CardId.Sanga) || wall && (state.Removed & Thunder) != 0)
                    starts |= Wind;
                if (Bot.HasInHand(CardId.Kazejin) || Bot.HasInDeck(CardId.Kazejin) || wall && (state.Removed & Wind) != 0)
                    starts |= Thunder;
            }
            return starts;
        }

        private bool CanBanish()
        {
            return !resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
                && !Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true)
                && !Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true);
        }

        private bool QixingActive()
        {
            return CanBanish() && Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.Qixing)
                && !DefaultCheckWhetherCardIsNegated(c));
        }

        private int QixingDamage(bool specialSummon)
        {
            if (!QixingActive()) return 0;
            return (_qixingSpellUsed ? 0 : 1200) + (specialSummon && !_qixingMonsterUsed ? 1200 : 0);
        }

        public override bool OnPreActivate(ClientCard card)
        {
            if (!base.OnPreActivate(card)) return false;
            // Qixing can remove a newly activated spell/trap and burn before
            // it resolves, even on a Draw Phase response like Called. Grave
            // effects that banish themselves as cost leave no card to remove.
            if (Bot.LifePoints > 1200 || card.Controller != 0 || !card.HasType(CardType.Spell | CardType.Trap)
                || card.HasType(CardType.Counter) || Duel.Phase == DuelPhase.Damage || Duel.Phase == DuelPhase.DamageCal
                || !(card.Location == CardLocation.Hand || card.Location == CardLocation.SpellZone && card.IsFacedown())
                || _qixingSpellUsed || !QixingActive()) return true;
            // During chain building the activation is visible but has not yet
            // reached OnChainSolved. The same effect cannot respond twice.
            return Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1
                && link.ActivateLocation == CardLocation.MonsterZone && link.IsActivateCode(CardId.Qixing)
                && link.ActivateDescription == Util.GetStringId(CardId.Qixing, 2));
        }

        private bool NormalStarterOffered()
        {
            return Duel.MainPhase.SummonableCards.Any(c => c.Controller == 0 && c.IsCode(CardId.Prisma, CardId.Tank));
        }

        private bool CanChainCalled()
        {
            return Duel.CurrentChainInfo.Count != 0 && Duel.SolvingChainIndex == 0 && !AI.HaveSelectedCards()
                && CanBanish() && !Bot.HasInSpellZone(CardId.Necrovalley, true, true)
                && !Enemy.HasInSpellZone(CardId.Necrovalley, true, true)
                && !Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 0 && c.IsActivateCode(CardId.Called));
        }

        private bool StopMirrorjadeWipe()
        {
            // Called must resolve before Mirrorjade registers its End Phase
            // destruction. A pending Guardian trigger can rebuild an empty field.
            if (!CanChainCalled()) return false;
            if (Bot.GetMonsterCount() == 0 && !Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 0
                && c.HasLocation(CardLocation.Grave | CardLocation.Removed)
                && c.IsActivateCode(CardId.Combined, CardId.WindWater, CardId.ThunderWind, CardId.WaterThunder))) return false;
            return BanishGraveTrigger(CardId.Mirrorjade, 1);
        }

        private bool StopScarredDragon()
        {
            // The summon can also destroy our attack-position monsters when
            // Scarred was used as material for a DARK Dragon Synchro.
            return CanChainCalled() && !DefaultSpellWillBeNegated() && Bot.GetFaceupMonsters().Any(c => c.IsAttack())
                && BanishGraveTrigger(CardId.ScarredDragon, 0);
        }

        private ClientCard GraveTriggerAt(int index, int id, int offset)
        {
            ChainInfo link = Duel.CurrentChainInfo[index];
            if (link.ActivatePlayer != 1 || link.ActivateLocation != CardLocation.Grave
                || !link.IsActivateCode(id) || link.ActivateDescription != Util.GetStringId(id, offset)
                || Duel.NegatedChainIndexList.Contains(index + 1) || DefaultCheckWhetherCardIdIsNegated(id)) return null;
            ClientCard target = link.RelatedCard;
            if (target.Controller == 1 && target.Location == CardLocation.Grave && target.IsCode(id)
                && Enemy.Graveyard.Contains(target)) return target;
            // Scarred can still resolve after leaving the GY. Called can
            // negate it through another copy with the same original name,
            // even though Scarred's current name is Red Dragon Archfiend.
            if (id != CardId.ScarredDragon || link.ActivateOriginalCodeRule != CardId.ScarredDragon) return null;
            return Enemy.Graveyard.FirstOrDefault(c => c.Controller == 1 && c.Location == CardLocation.Grave
                && c.IsFaceup() && c.IsMonster() && c.OriginalCodeRule == link.ActivateOriginalCodeRule);
        }

        private bool BanishGraveTrigger(int id, int offset)
        {
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                ClientCard target = GraveTriggerAt(i, id, offset);
                if (target == null) continue;
                AI.SelectCard(target);
                return true;
            }
            return false;
        }

        private bool StopTearFusion()
        {
            if (!CanChainCalled() || DefaultSpellWillBeNegated()) return false;
            // Resolve from the top of the chain. Each Fusion needs its own
            // triggering card. A higher shuffle targeting that copy already
            // removes it, while a shuffler merely in the GY may never be used.
            var returning = new HashSet<ClientCard>();
            for (int i = Duel.CurrentChainInfo.Count - 1; i >= 0; i--)
            {
                ChainInfo link = Duel.CurrentChainInfo[i];
                if (link.IsActivateCode(CardId.Keldo, CardId.Mudora)
                    && !Duel.NegatedChainIndexList.Contains(i + 1) && !DefaultCheckWhetherCardIsNegated(link.RelatedCard))
                    returning.UnionWith(link.Targets);
                if (!link.IsActivateCode(CardId.Scheiren, CardId.Havnis, CardId.Merrli)) continue;
                ClientCard target = GraveTriggerAt(i, link.ActivateId, 1);
                if (target == null || returning.Contains(target)) continue;
                AI.SelectCard(target);
                return true;
            }
            return false;
        }

        private bool StopRedRising()
        {
            if (!CanChainCalled() || DefaultSpellWillBeNegated()) return false;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                ChainInfo link = Duel.CurrentChainInfo[i];
                // The Synchro Summon trigger revives one specific Resonator.
                // Red Rising's later Graveyard effect has two targets instead.
                if (link.ActivatePlayer != 1 || link.ActivateLocation != CardLocation.MonsterZone
                    || !link.IsActivateCode(CardId.RedRisingDragon)
                    || link.ActivateDescription != Util.GetStringId(CardId.RedRisingDragon, 0)
                    || link.Targets.Count != 1 || Duel.NegatedChainIndexList.Contains(i + 1)
                    || DefaultCheckWhetherCardIsNegated(link.RelatedCard)
                    || Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 0 && c.IsActivateCode(CardId.Imperm)
                        && c.Targets.Contains(link.RelatedCard))) continue;
                ClientCard target = link.Targets[0];
                if (target.Controller != 1 || target.Location != CardLocation.Grave || !target.IsMonster()
                    || !target.HasSetcode(0x57) || !Enemy.Graveyard.Contains(target)) continue;
                AI.SelectCard(target);
                return true;
            }
            return false;
        }

        private bool ProtectGuardian()
        {
            // A material's draw can be chained above Baxia's shuffle. Protect
            // the Fusion before spending our response on that draw.
            if (Duel.Player != 1 || Card.Location != CardLocation.SpellZone || !Card.IsFacedown()
                || AI.HaveSelectedCards() || !Live()
                || Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 0 && c.IsActivateCode(CardId.Imperm))) return false;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                ChainInfo link = Duel.CurrentChainInfo[i];
                if (link.ActivatePlayer != 1 || link.ActivateLocation != CardLocation.MonsterZone
                    || !link.IsActivateCode(CardId.Baxia) || link.ActivateDescription != Util.GetStringId(CardId.Baxia, 0)
                    || Duel.NegatedChainIndexList.Contains(i + 1)
                    || !link.Targets.Any(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                        && c.IsFaceup() && c.IsCode(CardId.Combined, CardId.WindWater, CardId.ThunderWind, CardId.WaterThunder)))
                    continue;
                ClientCard baxia = link.RelatedCard;
                if (baxia.Controller != 1 || baxia.Location != CardLocation.MonsterZone || !baxia.IsFaceup()
                    || !baxia.IsCode(CardId.Baxia) || DefaultCheckWhetherCardIsNegated(baxia)
                    || baxia.IsShouldNotBeTarget() || baxia.IsShouldNotBeSpellTrapTarget()) continue;
                AI.SelectCard(baxia);
                return true;
            }
            return false;
        }

        private bool MirrorjadeCanRespond(ClientCard card)
        {
            return card.IsCode(CardId.Mirrorjade) && card != _spentMirrorjade && Enemy.ExtraDeck.Count > 0
                && !DefaultCheckWhetherCardIsNegated(card) && !card.IsShouldNotBeTarget()
                && !card.IsShouldNotBeSpellTrapTarget()
                && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra);
        }

        private bool Impermanence()
        {
            // Mo Ye can still become Synchro Material with another token.
            // Save our set trap for removal while Wind and Water covers spells.
            if (Duel.Player == 1 && Duel.Phase == DuelPhase.Main1 && Card.Location == CardLocation.SpellZone
                && Card.IsFacedown() && Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 1
                    && c.ActivateLocation == CardLocation.MonsterZone && c.IsActivateCode(CardId.MoYe))
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.WindWater) && !DefaultCheckWhetherCardIsNegated(c)))
                return false;
            // A summon or Wall closes the hand window. Only preempt a live
            // threat to an offered play, leaving chain responses unchanged.
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || Duel.MainPhase == null
                || Duel.CurrentChain.Count != 0 || CurrentTiming != -1 || AI.SelectingEffectYn
                || Card.Location != CardLocation.Hand || !Duel.MainPhase.ActivableCards.Contains(Card)
                || !Bot.IsFieldEmpty()) return DefaultInfiniteImpermanence();
            if (!CanBanish() || AI.HaveSelectedCards() || Bot.LifePoints <= QixingDamage(false)) return false;
            var targets = Enemy.GetFaceupMonsters().Where(c => !DefaultCheckWhetherCardIsNegated(c)
                && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeSpellTrapTarget());
            bool special = Duel.MainPhase.SpecialSummonableCards.Any(c => c.Controller == 0 && c.IsCode(Guardians))
                || Duel.MainPhase.ActivableCards.Any(c => c.Controller == 0
                    && (c.IsCode(CardId.Deployment, CardId.DarkElement) || c.IsCode(CardId.HeroLives) && HeroHasFollowUp())
                    && !DefaultSpellWillBeNegated(c));
            ClientCard target = null;
            if (!_qixingMonsterUsed && special || !_qixingSpellUsed && WallOffered())
                target = targets.FirstOrDefault(c => c.IsCode(CardId.Qixing));
            if (target == null && !_chixiaoUsed && NormalStarterOffered()
                && !Enemy.HasInSpellZone(CardId.Necrovalley, true, true)
                && Enemy.Graveyard.Any(c => c.HasSetcode(0x16b) || c.IsMonster() && c.HasRace(CardRace.Wyrm)))
                target = targets.FirstOrDefault(c => c.IsCode(CardId.Chixiao));
            // Mirrorjade banishes without targeting. Use the empty-field
            // window while it cannot choose our monster. A nonempty opposing
            // Extra Deck leaves the Fusion cost possible but unconfirmed.
            // A set response can replace the target with another Fusion.
            // Keep the trap for the new threat in that case.
            if (target == null && (special || NormalStarterOffered()) && !EnemyHasSetBackrow())
                target = targets.FirstOrDefault(MirrorjadeCanRespond);
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool DeploymentBeforeHero()
        {
            // Deployment costs no LP. If its monster is banished we can still
            // use Hero Lives, and Wall or Tank can retrieve the removed piece.
            if (_qixingMonsterUsed || !QixingActive() || Bot.LifePoints <= QixingDamage(true)
                || !Duel.MainPhase.ActivableCards.Any(c => c.Controller == 0 && c.IsCode(CardId.HeroLives)
                    && !DefaultSpellWillBeNegated(c))) return false;
            // A surviving Wall lets a normal Tank destroy Qixing before either
            // special summon. A single new Wall is exposed to its other banish.
            return !Duel.MainPhase.SummonableCards.Any(c => c.Controller == 0 && c.IsCode(CardId.Tank))
                || !(Bot.HasInSpellZone(CardId.Wall, true, true) || _qixingSpellUsed && WallOffered()
                    || Bot.Hand.Count(c => c.IsCode(CardId.Wall)) > 1);
        }

        private bool HeroLives()
        {
            // A special summoned Prisma can be banished before it can pay
            // its ignition cost. A normal summon avoids that trigger.
            if ((Bot.LifePoints + 1) / 2 <= QixingDamage(true)) return false;
            if (!_qixingMonsterUsed && QixingActive() && NormalStarterOffered()) return false;
            return HeroHasFollowUp();
        }

        private bool HeroHasFollowUp()
        {
            if (Bot.GetFaceupMonsters().Any() || !Bot.HasInDeck(CardId.Prisma) || !Bot.HasInDeck(Pieces))
                return false;
            if (DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)) return false;
            if (_heroAttempts > 0 && (_heroAttempts >= 2 || !CanFinish())) return false;
            Materials state = Observe();
            // Prisma alone supplies only one distinct name. Hold the LP payment
            // for a pair, the last missing name, or a live Riryoku conversion.
            if (Bot.HasInHand(CardId.Tank) || Bot.HasInHand(CardId.Prisma) || Bot.HasInHand(CardId.Deployment)
                || Bot.HasInHandOrInSpellZone(CardId.Wall)
                || Bot.HasInHand(CardId.Ghoul) && Bot.HasInDeck(CardId.Wall) && DefaultCheckWhetherBotCanSearch())
                return true;
            int missing = Pieces.Count(id => (state.All & NameBit(id)) == 0);
            if (missing == 0)
                return Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Bot.HasInHand(CardId.Riryoku)
                    && Bot.LifePoints >= Enemy.LifePoints
                    && (Bot.LifePoints + 1) / 2 < Enemy.LifePoints;
            return state.Field != 0 || missing <= 1 + Bot.Hand.Count(c => c.IsCode(CardId.Foolish));
        }

        private bool CanFinish()
        {
            if (Duel.Player != 0 || Duel.Turn <= 1 || Duel.Phase != DuelPhase.Main1
                || Duel.MainPhase == null || !Duel.MainPhase.CanBattlePhase
                || Bot.LifePoints >= Enemy.LifePoints || !Bot.HasInDeck(CardId.Riryoku)
                || !DefaultCheckWhetherBotCanSearch() || Bot.HasInHand(CardId.Riryoku)) return false;
            if (_thunderSearchUsed || DefaultCheckWhetherCardIdIsNegated(CardId.ThunderWind)
                || Enemy.HasInSpellZone(_CardId.SkillDrain, true, true)) return false;
            ClientCard fusion = Bot.ExtraDeck.FirstOrDefault(c => c.IsCode(CardId.ThunderWind));
            if (fusion == null || fusion.Data == null) return false;
            if (Enemy.GetMonsterCount() == 0) return true;
            // Riryoku grants the opponent's remaining LP as ATK. Just one
            // accessible attack-position monster at or below base ATK suffices.
            int remaining = (Enemy.LifePoints + 1) / 2;
            return Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack <= fusion.Data.Attack
                && BattleMargin(fusion, c, fusion.Data.Attack + remaining) >= remaining);
        }

        private bool NeedAttackReduction()
        {
            return Duel.Player == 0 && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1
                && Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack >= 2450
                    && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget());
        }

        private int BattleMargin(ClientCard attacker, ClientCard defender, int power)
        {
            // The pre-battle rules use temporary power values. A projection
            // for a Fusion still in the Extra Deck must not change live values.
            int previousAttack = attacker.RealPower;
            int previousDefense = defender.RealPower;
            try
            {
                attacker.RealPower = power;
                defender.RealPower = GetBattleTargetPower(defender);
                return OnPreBattleBetween(attacker, defender) ? attacker.RealPower - defender.RealPower : int.MinValue;
            }
            finally
            {
                attacker.RealPower = previousAttack;
                defender.RealPower = previousDefense;
            }
        }

        private ClientCard BattleTarget(ClientCard attacker, IList<ClientCard> defenders, bool lethalOnly)
        {
            ClientCard fallback = null;
            ClientCard finisher = null;
            int power = attacker.GetAttackPower();
            foreach (ClientCard defender in defenders.Where(c => c.Controller == 1 && c.Location == CardLocation.MonsterZone)
                .OrderByDescending(GetBattleTargetPower))
            {
                int defense = GetBattleTargetPower(defender);
                bool lethal = defender.IsFaceup() && defender.IsAttack() && power - defense >= Enemy.LifePoints;
                if (lethalOnly && !lethal) continue;
                int margin = BattleMargin(attacker, defender, power);
                if (lethal && margin >= Enemy.LifePoints) finisher = defender;
                if (fallback == null && (margin > 0 || margin == 0 && attacker.IsLastAttacker && defender.IsAttack()))
                    fallback = defender;
            }
            return finisher ?? (lethalOnly ? null : QixingTarget(attacker, defenders) ?? fallback);
        }

        private ClientCard QixingTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (!attacker.IsCode(CardId.Combined) || !attacker.IsAttack() || !_qixingMonsterUsed || _qixingSpellUsed
                || !CanBanish() || !(Bot.HasInHand(CardId.Wall)
                    || Bot.GetSpells().Any(c => c.IsFacedown() && c.IsCode(CardId.Wall)))) return null;
            return defenders.FirstOrDefault(c => c.Controller == 1 && c.Location == CardLocation.MonsterZone
                && c.IsFaceup() && c.IsCode(CardId.Qixing) && !DefaultCheckWhetherCardIsNegated(c)
                && !c.IsMonsterInvincible() && BattleMargin(attacker, c, attacker.GetAttackPower()) > 0);
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            // After Riryoku, attacking a weaker monster can end the duel even
            // when beating the opponent's strongest monster leaves them alive.
            foreach (ClientCard attacker in attackers.Where(c => c.IsCode(Guardians)))
            {
                ClientCard target = BattleTarget(attacker, defenders, true);
                if (target != null) return AI.Attack(attacker, target);
            }
            // Only after checking all immediate wins, follow through on the
            // deferred Wall even if a larger enemy would also lose in battle.
            foreach (ClientCard attacker in attackers.Where(c => c.IsCode(CardId.Combined)))
            {
                ClientCard target = QixingTarget(attacker, defenders);
                if (target != null) return AI.Attack(attacker, target);
            }
            return base.OnBattle(attackers, defenders);
        }

        public override IList<ClientCard> OnSelectLegalAttackTarget(ClientCard attacker,
            ClientCard preferred, IList<ClientCard> legalTargets, bool cancelable)
        {
            // The battle command only lists attackers. Reassess the actual
            // offer in case a replay or attack restriction changed our target.
            if (attacker != null && attacker.IsCode(Guardians))
            {
                ClientCard target = BattleTarget(attacker, legalTargets, false);
                if (target != null) return new List<ClientCard> { target };
                if (cancelable) return new List<ClientCard>();
            }
            return base.OnSelectLegalAttackTarget(attacker, preferred, legalTargets, cancelable);
        }

        private bool Foolish()
        {
            if (DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck)) return false;
            Materials state = Observe();
            return CanSendDarkGuardian() || Pieces.Any(id => (state.All & NameBit(id)) == 0 && Bot.HasInDeck(id));
        }

        private bool CanSendDarkGuardian()
        {
            Materials state = Observe();
            if (Bot.HasInHand(CardId.DarkElement) && Bot.Graveyard.Any(c => c.IsCode(Guardians))) return false;
            return Bot.HasInDeck(CardId.DarkGuardian) &&
                (Bot.HasInHand(CardId.DarkElement) || (state.All | state.Removed) == Trio);
        }

        private bool Recover()
        {
            Materials state = Observe();
            int missing = Trio & ~state.All;
            // A second copy can pay for an already offered Combined without
            // breaking up Kazejin and Suijin on the field. Recheck the actual
            // offers after resolution, since the recovery can be interrupted.
            if (missing == 0 && (state.Field & (Wind | Water)) == (Wind | Water)
                && (state.Reserve == (Thunder | Wind) || state.Reserve == (Thunder | Water))
                && Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && Duel.CurrentChain.Count == 0 && CurrentTiming == -1 && Duel.MainPhase != null
                && Duel.MainPhase.ActivableCards.Contains(Card) && Bot.HasInExtra(CardId.WindWater)
                && Duel.MainPhase.SpecialSummonableCards.Any(c => c.Controller == 0
                    && c.Location == CardLocation.Extra && c.IsCode(CardId.Combined))
                && CanBanish() && !CanFinish() && Util.GetBotAvailZonesFromExtraDeck(CardType.Fusion) != 0
                && !Bot.HasInSpellZone(CardId.Necrovalley, true, true) && !Enemy.HasInSpellZone(CardId.Necrovalley, true, true))
                missing = Trio & ~state.Reserve;
            return (missing & state.Removed) != 0 || DefaultCheckWhetherBotCanSearch()
                && Pieces.Any(id => (NameBit(id) & missing) != 0 && Bot.HasInDeck(id));
        }

        private bool CombinedCanClearQixing()
        {
            if (!_qixingMonsterUsed || _qixingSpellUsed || Duel.Player != 0 || Duel.Turn <= 1
                || Duel.Phase != DuelPhase.Main1 || Duel.MainPhase == null || !Duel.MainPhase.CanBattlePhase
                || !CanBanish()) return false;
            // Recheck both before and after the summon. Once battle removes
            // Qixing, Wall can resolve in Main Phase 2 without the 1200 burn.
            foreach (ClientCard qixing in Enemy.GetFaceupMonsters().Where(c => c.IsCode(CardId.Qixing)
                && !DefaultCheckWhetherCardIsNegated(c) && !c.IsMonsterInvincible()))
            {
                if (Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Combined) && c.IsAttack() && !c.Attacked
                    && BattleMargin(c, qixing, c.GetAttackPower()) > 0)) return true;
                if (Duel.MainPhase.SpecialSummonableCards.Any(c => c.Controller == 0 && c.Location == CardLocation.Extra
                    && c.IsCode(CardId.Combined) && c.Data != null && BattleMargin(c, qixing, c.Data.Attack) > 0)) return true;
            }
            return false;
        }

        private bool PlayWall()
        {
            if (Card.Location == CardLocation.SpellZone && Card.IsFaceup()) return false;
            if (Bot.LifePoints <= QixingDamage(false) || CombinedCanClearQixing()) return false;
            // The legal target list may have excluded Qixing, or the attack
            // failed. Do not lose the last Wall to its still-live response.
            if (Duel.Phase == DuelPhase.Main2 && _qixingMonsterUsed && QixingDamage(false) > 0
                && Bot.Hand.Count(c => c.IsCode(CardId.Wall)) <= 1) return false;
            if (!Bot.HasInSpellZone(CardId.Wall, true, true)) return true;
            return Bot.GetSpellCountWithoutField() < 5 && Observe().All != Trio;
        }

        private bool GhoulEffect()
        {
            if (Card.Location == CardLocation.Hand)
                return Bot.HasInDeck(CardId.Wall) && DefaultCheckWhetherBotCanSearch();
            if (Card.Location != CardLocation.Grave) return false;
            ClientCard enemy = Enemy.BattlingMonster;
            ClientCard own = Bot.BattlingMonster;
            if (enemy == null) return false;
            // Chengying can replace effect destruction by banishing a grave
            // card. Both banishes widen the ATK gap. Save Ghoul for another
            // battle unless taking this hit would already end the duel.
            if (enemy.IsFaceup() && enemy.IsCode(CardId.Chengying) && !DefaultCheckWhetherCardIsNegated(enemy)
                && Enemy.Graveyard.Count > 0)
            {
                int damage = own == null ? enemy.Attack : own.IsAttack() ? enemy.GetDefensePower() - own.Attack : 0;
                return damage >= Bot.LifePoints;
            }
            return own == null || enemy.GetDefensePower() >= own.GetDefensePower()
                || enemy.IsMonsterDangerous() || enemy.IsMonsterInvincible();
        }

        private bool GuardianEffect()
        {
            // Leaving the field is a distinct trigger, including after a
            // disabled monster was removed. Its location can now be banished.
            if (Card.Location != CardLocation.MonsterZone)
                return Card.Location == CardLocation.Grave || Card.Location == CardLocation.Removed;
            if (!Live()) return false;
            if (Card.IsCode(CardId.WindWater))
            {
                // Crimson Gaia does nothing on activation. Negating that
                // effect would leave it in play for its separate search.
                ChainInfo link = Duel.CurrentChainInfo.LastOrDefault();
                if (link != null && link.ActivatePlayer == 1 && link.ActivateLocation == CardLocation.SpellZone
                    && link.IsActivateCode(CardId.CrimsonGaia) && link.ActivateDescription == 0) return false;
            }
            if (Card.IsCode(CardId.ThunderWind)) return DefaultCheckWhetherBotCanSearch();
            if (Card.IsCode(CardId.WaterThunder))
                return Enemy.GetFaceupMonsters().Any(c => c.IsAttack() && c.Attack > 0)
                    && (Duel.Player == 0 ? Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Battle
                        : Enemy.BattlingMonster != null || Duel.Phase == DuelPhase.BattleStart);
            return Duel.LastChainPlayer == 1;
        }

        private bool LiveGravityBind(ClientCard card)
        {
            return card.Controller == 1 && card.Location == CardLocation.SpellZone && card.IsFaceup()
                && card.IsCode(CardId.GravityBind) && !DefaultCheckWhetherCardIsNegated(card)
                && !card.IsShouldNotBeTarget() && !card.IsShouldNotBeSpellTrapTarget();
        }

        private bool DoubleAttackEffect()
        {
            if (Card.Location == CardLocation.Grave) return Recover();
            if (Duel.LastChainPlayer == 0) return false;
            // This spell is offered even when only our own cards are legal.
            return Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c => !c.IsShouldNotBeTarget()
                && !c.IsShouldNotBeSpellTrapTarget() && (c.Location == CardLocation.MonsterZone
                    || c.IsFacedown() || c.HasType(CardType.Continuous | CardType.Field | CardType.Equip)));
        }

        private bool PreyEffect()
        {
            if (Card.Location == CardLocation.Grave) return Recover() && Duel.LastChainPlayer != 0;
            int i = Card.Sequence;
            if (i < 0 || i > 4 || Bot.MonsterZone[i] != null) return false;
            return OppositeMonster(i) || Duel.Player == 0 && Duel.Phase == DuelPhase.Main1
                || Enemy.BattlingMonster != null && Bot.GetMonsterCount() == 0 || Util.IsChainTarget(Card);
        }

        private bool OppositeMonster(int column)
        {
            return Enemy.MonsterZone[4 - column] != null || column == 1 && Enemy.MonsterZone[6] != null
                || column == 3 && Enemy.MonsterZone[5] != null;
        }

        public override int OnSelectOption(IList<int> options)
        {
            int free = options.IndexOf(Util.GetStringId(CardId.Tank, 0));
            return free >= 0 ? free : base.OnSelectOption(options);
        }

        private bool DelayMirrorjadeRemoval()
        {
            // Destroying Mirrorjade now can let a set Fusion spell replace it
            // before Combined arrives. With all three pieces placed, save the
            // removal for Double Attack so a banished Combined can bring out
            // Wind and Water in time to answer the follow-up spell.
            return Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && Enemy.GetMonsterCount() == 1
                && EnemyHasSetBackrow() && CanBanish() && !Enemy.GetSpells().Any(LiveGravityBind)
                && Enemy.GetFaceupMonsters().Any(c => c.IsSpecialSummoned && MirrorjadeCanRespond(c))
                && Observe().Field == Trio && !Bot.GetFaceupMonsters().Any(c => c.IsCode(Guardians))
                && Bot.HasInExtra(CardId.Combined) && Bot.HasInExtra(CardId.WindWater)
                && Util.GetBotAvailZonesFromExtraDeck(CardType.Fusion) != 0
                && !DefaultCheckWhetherCardIdIsNegated(CardId.Combined)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.WindWater)
                && Bot.Hand.Any(c => c.IsCode(CardId.DoubleAttack) && !DefaultSpellWillBeNegated(c));
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Tank, CardId.Prey)
                && desc == Util.GetStringId(link.ActivateId, 2))
                return Enemy.GetMonsterCount() > 0 && !(link.IsActivateCode(CardId.Tank) && DelayMirrorjadeRemoval());
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player != 0 || location != CardLocation.MonsterZone && location != CardLocation.SpellZone)
                return base.OnSelectPlace(cardId, player, location, available);
            var columns = new[] { 2, 1, 3, 0, 4 }.Where(i => (available & (1 << i)) != 0);
            if (location == CardLocation.MonsterZone)
            {
                int main = columns.Where(i => Bot.MonsterZone[i] == null)
                    .OrderBy(i => Bot.SpellZone[i] != null && Bot.SpellZone[i].IsCode(CardId.Prey))
                    .Select(i => 1 << i).FirstOrDefault();
                return main != 0 ? main : available & -available;
            }
            return columns.OrderBy(i => Bot.SpellZone[i] != null)
                .ThenBy(i => cardId == CardId.Prey && Bot.MonsterZone[i] != null)
                .ThenBy(i => infiniteImpermanenceNegatedColumns.Contains(i))
                .ThenByDescending(i => cardId == CardId.Prey && OppositeMonster(i))
                .ThenByDescending(i => cardId == CardId.Imperm && Enemy.SpellZone[4 - i] != null)
                .ThenBy(i => Enemy.SpellZone[4 - i] != null && Enemy.SpellZone[4 - i].IsFacedown())
                .Select(i => 1 << i).FirstOrDefault();
        }

        private static int SpendOrder(ClientCard card)
        {
            if (card.Location == CardLocation.Removed) return 0;
            if (card.Location == CardLocation.Grave) return 1;
            if (card.Location == CardLocation.Hand) return 2;
            if (card.Location == CardLocation.SpellZone) return 3;
            return card.IsCode(CardId.Prisma) ? 4 : 5;
        }

        private ClientCard SpareForWindWater(IList<ClientCard> cards)
        {
            // Dark Guardian would otherwise recycle the last eligible target
            // for Wind and Water's leave-field summon. Keep a field pair or a
            // complete set for Combined intact, and never spend an attacker.
            if (!Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.WindWater) && c.IsSpecialSummoned)) return null;
            Materials state = Observe();
            if (state.All == Trio || Bot.Banished.Where(c => c.IsFaceup() && c.IsCode(CardId.Kazejin, CardId.Suijin))
                .GroupBy(c => c.CurrentCode).Any(group => group.Count() > 1)) return null;
            int spare = state.Reserve & state.Removed & (Wind | Water);
            if (spare == 0 && (state.Field == Wind || state.Field == Water)) spare = state.Field & state.Removed;
            // Choose the same name across successive material prompts so a
            // second duplicate is never spent just to keep two targets.
            int name = (spare & Wind) != 0 ? Wind : spare & Water;
            if (name == 0 || !cards.Any(c => c.Controller == 0 && c.Location == CardLocation.Removed
                && c.IsFaceup() && NameBit(c.CurrentCode) == name)) return null;
            return cards.Where(c => c.Controller == 0 && NameBit(c.CurrentCode) == name
                && (c.Location == CardLocation.Grave || c.Location == CardLocation.Hand
                    || c.Location == CardLocation.SpellZone && c.IsFaceup() && state.Field == name))
                .OrderBy(SpendOrder).FirstOrDefault();
        }

        private IEnumerable<ClientCard> SelectMaterials(IList<ClientCard> cards, int hint)
        {
            if (_procedure == 0 || Duel.CurrentChain.Count != 0) return null;
            int names = Trio;
            CardLocation zones = CardLocation.Onfield;
            ClientCard spare = null;
            if (_procedure == CardId.DarkGuardian && hint == HintMsg.ToDeck)
            {
                zones |= CardLocation.Grave | CardLocation.Hand | CardLocation.Removed;
                spare = SpareForWindWater(cards);
            }
            else if (_procedure == CardId.OriginalGuardian && hint == HintMsg.Release)
                zones = CardLocation.MonsterZone;
            else if (hint == HintMsg.FusionMaterial)
            {
                if (_procedure == CardId.Combined) zones |= CardLocation.Grave | CardLocation.Hand;
                else if (_procedure == CardId.WindWater) names = Wind | Water;
                else if (_procedure == CardId.ThunderWind) names = Thunder | Wind;
                else if (_procedure == CardId.WaterThunder) names = Water | Thunder;
                else return null;
            }
            else return null;
            return cards.Where(c => c.Controller == 0 && (c.Location & zones) != 0 && (NameBit(c.CurrentCode) & names) != 0)
                .OrderBy(c => c == spare ? -1 : SpendOrder(c)).GroupBy(c => c.CurrentCode).Select(g => g.First());
        }

        private IEnumerable<ClientCard> SelectPiece(IList<ClientCard> cards, int source, bool onField, bool reserve)
        {
            Materials observed = Observe();
            bool finisher = CanFinish();
            int finishingStarts = finisher && source == CardId.Prisma ? PrismaFinishingStarts(observed) : 0;
            bool reduceAttack = !finisher && NeedAttackReduction();
            bool recycle = Bot.HasInHandOrInGraveyard(CardId.DarkGuardian);
            CardLocation zones = CardLocation.Deck;
            if (source == CardId.Deployment) zones |= CardLocation.Hand;
            if (source == CardId.Wall || source == CardId.Tank) zones |= CardLocation.Hand | CardLocation.Removed;
            if (source == CardId.DoubleAttack || source == CardId.DarkElement || source == CardId.Prey || source == CardId.Riryoku)
                zones = DefaultCheckWhetherBotCanSearch() ? CardLocation.Deck | CardLocation.Removed : CardLocation.Removed;
            if (source == CardId.WindWater || source == CardId.ThunderWind || source == CardId.WaterThunder)
                zones = CardLocation.Removed;
            // Only break a tie between copies of the same name. When the
            // Deck copy is legal, leave the last banished target available
            // for Wind and Water if the opponent removes it.
            int keepBanished = 0;
            if (!recycle && (zones & CardLocation.Deck) != 0 && (zones & CardLocation.Removed) != 0
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.WindWater) && c.IsSpecialSummoned))
            {
                var targets = Bot.Banished.Where(c => c.IsFaceup() && c.IsCode(CardId.Kazejin, CardId.Suijin)).ToList();
                if (targets.Count == 1 && cards.Any(c => c.Controller == 0 && c.Location == CardLocation.Deck
                    && c.CurrentCode == targets[0].CurrentCode)) keepBanished = targets[0].CurrentCode;
            }
            return cards.Where(c => c.Controller == 0 && (c.Location & zones) != 0 && NameBit(c.CurrentCode) != 0)
                .OrderByDescending(c => observed.Score(NameBit(c.CurrentCode), onField, reserve,
                    c.Location == CardLocation.Hand, finisher, reduceAttack, finishingStarts))
                .ThenBy(c => c.Location == CardLocation.Hand)
                .ThenByDescending(c => c.Location == CardLocation.Removed && !recycle && c.CurrentCode != keepBanished)
                .ThenByDescending(c => c.Location == CardLocation.Deck);
        }

        private static IEnumerable<ClientCard> Prefer(IList<ClientCard> cards, params int[] order)
        {
            return order.SelectMany(id => cards.Where(c => c.Controller == 0 && c.IsCode(id)));
        }

        private IEnumerable<ClientCard> Threats(IList<ClientCard> cards)
        {
            return cards.Where(c => c.Controller == 1 && (c.Location & CardLocation.Onfield) != 0)
                .OrderByDescending(c => c.IsFaceup() && c.IsMonsterDangerous())
                .ThenByDescending(c => c.Location == CardLocation.MonsterZone)
                .ThenByDescending(c => c.Attack);
        }

        private IEnumerable<ClientCard> Resolution(int source, IList<ClientCard> cards, int hint)
        {
            if (hint == HintMsg.ToField && (source == CardId.Wall || source == CardId.Tank))
                return SelectPiece(cards, source, true, false);
            if (hint == HintMsg.Destroy && (source == CardId.Tank || source == CardId.Prey)) return Threats(cards);
            if (source == CardId.Deployment && hint == HintMsg.Confirm)
                return Prefer(cards, CardId.Combined, CardId.WindWater, CardId.ThunderWind, CardId.WaterThunder);
            if (hint == HintMsg.SpSummon)
            {
                if (source == CardId.HeroLives) return Prefer(cards, CardId.Prisma);
                if (source == CardId.Deployment) return SelectPiece(cards, source, true, false);
                if (source == CardId.DarkElement)
                    return Prefer(cards, CardId.DarkGuardian, CardId.Combined, CardId.OriginalGuardian);
                if (source == CardId.Combined)
                    return Prefer(cards, CardId.WindWater, CardId.ThunderWind, CardId.WaterThunder, CardId.OriginalGuardian);
                if (source == CardId.WindWater || source == CardId.ThunderWind || source == CardId.WaterThunder)
                    return SelectPiece(cards, source, true, false);
            }
            if (hint == HintMsg.AddToHand)
            {
                if (source == CardId.Ghoul) return Prefer(cards, CardId.Wall);
                if (source == CardId.ThunderWind)
                {
                    // A boost cannot win this battle while Gravity Bind is
                    // active. Use the search to let our Guardians attack.
                    if (!Bot.HasInHandOrInSpellZone(CardId.DoubleAttack) && Enemy.GetSpells().Any(LiveGravityBind))
                    {
                        ClientCard removal = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Deck
                            && c.IsCode(CardId.DoubleAttack));
                        if (removal != null) return new[] { removal };
                    }
                    if (Bot.LifePoints < Enemy.LifePoints && !Bot.HasInHand(CardId.Riryoku)
                        && cards.Any(c => c.IsCode(CardId.Riryoku))) return Prefer(cards, CardId.Riryoku);
                    if (Bot.Graveyard.Any(c => c.IsCode(Guardians)) && cards.Any(c => c.IsCode(CardId.DarkElement)))
                        return Prefer(cards, CardId.DarkElement);
                    return Prefer(cards, CardId.DoubleAttack, CardId.Wall, CardId.Prey, CardId.DarkElement, CardId.Riryoku);
                }
                if (source == CardId.DoubleAttack || source == CardId.Prey || source == CardId.Riryoku || source == CardId.DarkElement)
                    return SelectPiece(cards, source, false, true);
            }
            if (hint == HintMsg.ToGrave && source == CardId.Foolish)
            {
                if (CanSendDarkGuardian() && cards.Any(c => c.IsCode(CardId.DarkGuardian))) return Prefer(cards, CardId.DarkGuardian);
                return SelectPiece(cards, source, false, true);
            }
            if (hint == HintMsg.ToGrave && source == CardId.Goods)
                return Prefer(cards, CardId.Prey, CardId.DoubleAttack, CardId.Riryoku);
            if (hint == HintMsg.Remove && source == CardId.Sarcophagus)
                return SelectPiece(cards, source, false, true);
            return null;
        }

        private IEnumerable<ClientCard> Activation(int source, IList<ClientCard> cards, int hint)
        {
            if (source == CardId.Prisma && hint == HintMsg.Confirm)
                return Prefer(cards, CardId.Combined, CardId.WindWater, CardId.ThunderWind, CardId.WaterThunder);
            if (source == CardId.Prisma && hint == HintMsg.ToGrave)
                return SelectPiece(cards, source, true, true);
            if (hint == HintMsg.Destroy && source == CardId.Wall) return Threats(cards);
            if (hint == HintMsg.Destroy && source == CardId.DoubleAttack)
                // Every Guardian is Level 4 or higher. Clear the active trap
                // before considering monsters we can already beat in battle.
                return Threats(cards).OrderByDescending(LiveGravityBind)
                    .Concat(cards.Where(c => c.Controller == 0 && c.IsOnField())
                    .OrderBy(c => c.IsCode(Guardians)).ThenByDescending(c => c.IsCode(CardId.Prey))
                    .ThenBy(c => c.Attack));
            if (hint == HintMsg.Target && source == CardId.WaterThunder)
                return Threats(cards).Where(c => c.IsFaceup() && c.Attack > 0)
                    .OrderByDescending(c => c == Enemy.BattlingMonster).ThenByDescending(c => c.IsAttack())
                    .ThenByDescending(c => c.Attack);
            if (hint == HintMsg.Target && source == CardId.Riryoku)
                return cards.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.IsCode(Guardians))
                    .OrderByDescending(c => c.IsAttack()).ThenByDescending(c => c.Attack);
            if (hint == HintMsg.Remove && source == CardId.SevenStars)
                return cards.Where(c => c.Controller == 0).OrderByDescending(c => c.Location == CardLocation.Hand)
                    .ThenByDescending(c => Bot.Hand.Count(h => h.IsCode(c.Id)));
            return null;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
            ClientCard active = Duel.GetCurrentChainCard();
            IEnumerable<ClientCard> choices = null;
            if (solving != null)
            {
                if (solving.ActivatePlayer == 0) choices = Resolution(solving.ActivateId, cards, hint);
            }
            else if (active != null && active.Controller == 0)
                choices = Activation(active.Id, cards, hint);
            else if (active == null)
                choices = SelectMaterials(cards, hint);
            if (choices != null && min <= max)
            {
                List<ClientCard> result = choices.Distinct().Take(Math.Min(max, Math.Max(1, min))).ToList();
                if (result.Count >= min && result.Count > 0) return result;
                if (cancelable && min == 0) return new List<ClientCard>();
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }
    }
}
