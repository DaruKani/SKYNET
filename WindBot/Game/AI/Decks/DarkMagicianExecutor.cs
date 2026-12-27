using YGOSharp.OCGWrapper.Enums;
using System.Collections.Generic;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;

namespace WindBot.Game.AI.Decks
{
    [Deck("DarkMagician", "AI_DarkMagician")]
    public class DarkMagicianExecutor : DefaultExecutor
    {
        public class CardId
        {
            // Monsters
            public const int DarkMagician = 46986414; // Dark Magician
            public const int ApprenticeLllusionMagician = 30603688; // Apprentice Illusion Magician
            public const int WindwitchGlassBell = 71007216; // Windwitch - Glass Bell
            public const int PharaohsServant = 88570003; // Dark Magician, the Pharaoh's Servant (Overframe 88570004)
            public const int MagiciansRod = 7084129; // Magician's Rod
            public const int WindwitchIceBell = 43722862; // Windwitch - Ice Bell
            public const int AshBlossom = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int WindwitchSnowBell = 70117860; // Windwitch - Snow Bell

            // Spell Cards
            public const int DarkMagicalCurtain = 41350417; // Dark Magical Curtain (Overframe 41350418)
            public const int GazeOfTimaeus = 22283204; // The Gaze of Timaeus
            public const int SoulServant = 23020408; // Soul Servant
            public const int DarkMagicAttack = 2314238; // Dark Magic Attack
            public const int UpstartGoblin = 70368879; // Upstart Goblin
            public const int LllusionMagic = 73616671; // Illusion Magic
            public const int DarkMagicalCircle = 47222536; // Dark Magical Circle

            // Trap Cards
            public const int MagicianNavigation = 7922915; // Magician Navigation
            public const int EternalSoul = 48680970; // Eternal Soul
            public const int SolemnStrike = 40605147; // Solemn Strike

            // Extra Deck
            public const int DarkMagicianOfDestruction = 59400890; // Dark Magician of Destruction
            public const int RedEyesDarkDragoon = 37818794; // Red-Eyes Dark Dragoon (Overframe 37818795)
            public const int DarkMagicianTheDragonKnight = 41721210; // Dark Magician the Dragon Knight
            public const int CrystalWingSynchroDragon = 50954680; // Crystal Wing Synchro Dragon
            public const int OddEyesWingDragon = 58074177; // Odd-Eyes Wing Dragon
            public const int ClearWingFastDragon = 90036274; // Clear Wing Fast Dragon
            public const int WindwitchWinterBell = 14577226; // Windwitch - Winter Bell
            public const int OddEyesAbsoluteDragon = 16691074; // Odd-Eyes Absolute Dragon
            public const int Dracossack = 22110647; // Mecha Phantom Beast Dracossack
            public const int BigEye = 80117527; // Number 11: Big Eye
            public const int ApprenticeWitchling = 71384012; // Wee Witch's Apprentice
            public const int VentriloauistsClaraAndLucika = 1482001; // Clara & Rushka, the Ventriloduo
            public const int Masquerena = 65741786; // I:P Masquerena
            public const int LittleKnight = 29301450; // S:P Little Knight

            // Other card references
            public const int GrinderGolem = 75732622; // Grinder Golem
            public const int MagicianOfLllusion = 35191415; // Magician of Dark Illusion
            public const int SpellbookMagicianOfProphecy = 14824019; // Spellbook Magician of Prophecy
            public const int TheEyeOfTimaeus = 1784686; // The Eye of Timaeus
            public const int SpellbookOfKnowledge = 23314220; // Spellbook of Knowledge
            public const int SpellbookOfSecrets = 89739383; // Spellbook of Secrets
            public const int DarkMagicInheritance = 41735184; // Dark Magic Inheritance
            public const int WonderWand = 67775894; // Wonder Wand
            public const int TroymarePhoenix = 2857636; // Knightmare Phoenix
            public const int TroymareCerberus = 75452921; // Knightmare Cerberus
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int ElShaddollWinda = 94977269; // El Shaddoll Winda
            public const int DarkHole = 53129443; // Dark Hole
            public const int Ultimate = 86221741; // Raidraptor - Ultimate Falcon
            public const int LockBird = 94145021; // Droll & Lock Bird
            public const int Ghost = 59438930; // Ghost Ogre & Snow Rabbit
            public const int GiantRex = 80280944; // Giant Rex
            public const int UltimateConductorTytanno = 18940556; // Ultimate Conductor Tyranno
            public const int SummonSorceress = 61665245; // Summon Sorceress
            public const int CrystronNeedlefiber = 50588353; // Crystron Halqifibrax
            public const int FirewallDragon = 5043010; // Firewall Dragon
            public const int JackKnightOfTheLavenderDust = 28692962; // Mekk-Knight Purple Nightfall
            public const int JackKnightOfTheCobaltDepths = 92204263; // Mekk-Knight Indigo Eclipse
            public const int JackKnightOfTheCrimsonLotus = 56809158; // Mekk-Knight Red Moon
            public const int JackKnightOfTheGoldenBlossom = 29415459; // Mekk-Knight Yellow Star
            public const int JackKnightOfTheVerdantGale = 66022706; // Mekk-Knight Green Horizon
            public const int JackKnightOfTheAmberShade = 93020401; // Mekk-Knight Orange Sunset
            public const int JackKnightOfTheAzureSky = 20537097; // Mekk-Knight Blue Sky
            public const int MekkKnightMorningStar = 72006609; // Mekk-Knight of the Morning Star
            public const int JackKnightOfTheWorldScar = 38502358; // Mekk-Knight Spectrum Supreme
            public const int WhisperOfTheWorldLegacy = 62530723; // World Legacy Whispers
            public const int TrueDepthsOfTheWorldLegacy = 98935722; // World Legacy's Secret
            public const int KeyToTheWorldLegacy = 2930675; // World Legacy Key
        }

        public DarkMagicianExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            //counter
            AddExecutor(ExecutorType.Activate, CardId.SolemnStrike, SolemnStrikeeff);
            AddExecutor(ExecutorType.Activate, CardId.AshBlossom, ChainEnemy);
            AddExecutor(ExecutorType.Activate, CardId.CrystalWingSynchroDragon, CrystalWingSynchroDragoneff);
            AddExecutor(ExecutorType.Activate, CardId.MaxxC, MaxxCeff);
            //AddExecutor(ExecutorType.Activate, CardId.Scapegoat,Scapegoateff);

            // Use the DARK Extra Deck route before the Windwitch summon lock.
            AddExecutor(ExecutorType.Activate, CardId.RedEyesDarkDragoon, DragoonEffect);
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, CardId.Masquerena, MasquerenaEffect);
            AddExecutor(ExecutorType.Summon, CardId.MagiciansRod, MagiciansRodsummon);
            AddExecutor(ExecutorType.Activate, CardId.MagiciansRod, MagiciansRodeff);
            AddExecutor(ExecutorType.Activate, CardId.DarkMagicalCircle, OpeningCircle);
            AddExecutor(ExecutorType.Activate, CardId.DarkMagicalCurtain, CurtainEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.DarkMagicianOfDestruction, DestructionSummon);
            AddExecutor(ExecutorType.Activate, CardId.DarkMagicianOfDestruction, DestructionSearch);
            // Curtain first links before Soul. Rod first draws before linking.
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, () => curtainOpened && MasquerenaSummon());
            AddExecutor(ExecutorType.Activate, CardId.SoulServant, SoulServantEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, () => !curtainOpened && MasquerenaSummon());
            AddExecutor(ExecutorType.Activate, CardId.PharaohsServant, PharaohsServantEffect);
            AddExecutor(ExecutorType.Activate, CardId.GazeOfTimaeus, GazeEffect);
            AddExecutor(ExecutorType.SpellSet, CardId.GazeOfTimaeus, SetGaze);

            //first do
            AddExecutor(ExecutorType.Activate, CardId.UpstartGoblin, UpstartGoblineff);
            AddExecutor(ExecutorType.Activate, CardId.DarkMagicalCircle, DarkMagicalCircleeff);
            AddExecutor(ExecutorType.Activate, CardId.SpellbookOfSecrets, SpellbookOfSecreteff);
            AddExecutor(ExecutorType.Activate, CardId.DarkMagicInheritance, DarkMagicInheritanceeff);
            AddExecutor(ExecutorType.Activate, CardId.DarkMagicAttack, DarkMagicAttackeff);
            //trap set
            AddExecutor(ExecutorType.SpellSet, CardId.SolemnStrike);
            AddExecutor(ExecutorType.SpellSet, CardId.MagicianNavigation, MagicianNavigationset);
            AddExecutor(ExecutorType.SpellSet, CardId.EternalSoul, EternalSoulset);
            /*AddExecutor(ExecutorType.SpellSet, CardId.Scapegoat, Scapegoatset);            
            //sheep
            AddExecutor(ExecutorType.SpSummon, CardId.Hidaruma, Hidarumasp);
            AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuribohsp);
            AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, Linkuriboheff);
            AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider, Linkuribohsp);
            AddExecutor(ExecutorType.SpSummon, CardId.BorreloadDragon, BorreloadDragonsp);
            AddExecutor(ExecutorType.SpSummon, CardId.BorreloadDragon, BorreloadDragoneff);*/
            //plan A             
            AddExecutor(ExecutorType.Activate, CardId.WindwitchIceBell, WindwitchIceBelleff);
            AddExecutor(ExecutorType.Activate, CardId.WindwitchGlassBell, WindwitchGlassBelleff);
            AddExecutor(ExecutorType.Activate, CardId.WindwitchSnowBell, WindwitchSnowBellsp);
            AddExecutor(ExecutorType.SpSummon, CardId.WindwitchWinterBell, WindwitchWinterBellsp);
            AddExecutor(ExecutorType.Activate, CardId.WindwitchWinterBell, WindwitchWinterBelleff);

            AddExecutor(ExecutorType.SpSummon, CardId.CrystalWingSynchroDragon, CrystalWingSynchroDragonsp);
            // if fail
            AddExecutor(ExecutorType.SpSummon, CardId.ClearWingFastDragon, ClearWingFastDragonsp);
            AddExecutor(ExecutorType.Activate, CardId.ClearWingFastDragon, ClearWingFastDragoneff);
            // plan B
            //AddExecutor(ExecutorType.Activate, CardId.GrinderGolem, GrinderGolemeff);
            // AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, Linkuribohsp);
            //AddExecutor(ExecutorType.SpSummon, CardId.LinkSpider, LinkSpidersp);
            //AddExecutor(ExecutorType.SpSummon, CardId.AkashicMagician);
            //plan C
            AddExecutor(ExecutorType.SpSummon, CardId.OddEyesAbsoluteDragon, OddEyesAbsoluteDragonsp);
            AddExecutor(ExecutorType.Activate, CardId.OddEyesAbsoluteDragon, OddEyesAbsoluteDragoneff);
            AddExecutor(ExecutorType.Activate, CardId.OddEyesWingDragon, OddEyesWingEffect);
            //summon
            AddExecutor(ExecutorType.Summon, CardId.WindwitchGlassBell, WindwitchGlassBellsummonfirst);
            AddExecutor(ExecutorType.Summon, CardId.SpellbookMagicianOfProphecy, SpellbookMagicianOfProphecysummon);
            AddExecutor(ExecutorType.Activate, CardId.SpellbookMagicianOfProphecy, SpellbookMagicianOfProphecyeff);
            AddExecutor(ExecutorType.Summon, CardId.WindwitchGlassBell, WindwitchGlassBellsummon);
            //activate
            AddExecutor(ExecutorType.Activate, CardId.LllusionMagic, LllusionMagiceff);
            AddExecutor(ExecutorType.SpellSet, CardId.LllusionMagic, LllusionMagicset);
            AddExecutor(ExecutorType.Activate, CardId.SpellbookOfKnowledge, SpellbookOfKnowledgeeff);
            AddExecutor(ExecutorType.Activate, CardId.WonderWand, WonderWandeff);
            AddExecutor(ExecutorType.Activate, CardId.TheEyeOfTimaeus, TheEyeOfTimaeuseff);
            AddExecutor(ExecutorType.SpSummon, CardId.ApprenticeLllusionMagician, ApprenticeLllusionMagiciansp);
            AddExecutor(ExecutorType.Activate, CardId.ApprenticeLllusionMagician, ApprenticeLllusionMagicianeff);
            //other thing                     
            AddExecutor(ExecutorType.Activate, CardId.MagicianOfLllusion);
            AddExecutor(ExecutorType.Activate, CardId.MagicianNavigation, MagicianNavigationeff);
            AddExecutor(ExecutorType.Activate, CardId.EternalSoul, EternalSouleff);
            AddExecutor(ExecutorType.SpSummon, CardId.LittleKnight, LittleKnightSummon);
            AddExecutor(ExecutorType.SpSummon, CardId.BigEye, BigEyesp);
            AddExecutor(ExecutorType.Activate, CardId.BigEye, BigEyeeff);
            AddExecutor(ExecutorType.SpSummon, CardId.Dracossack, Dracossacksp);
            AddExecutor(ExecutorType.Activate, CardId.Dracossack, Dracossackeff);
            AddExecutor(ExecutorType.SpSummon, CardId.ApprenticeWitchling, ApprenticeWitchlingsp);
            AddExecutor(ExecutorType.Activate, CardId.ApprenticeWitchling, ApprenticeWitchlingeff);
            AddExecutor(ExecutorType.SpSummon, CardId.VentriloauistsClaraAndLucika, VentriloauistsClaraAndLucikasp);
            AddExecutor(ExecutorType.SpellSet, CardId.SoulServant, SetSoulServant);
            AddExecutor(ExecutorType.Repos, MonsterRepos);
        }

        // Both openers converge once Destruction and Rod can be linked.
        // Observe the actual attempts, field and grave again after every chain.
        private ClientCard pendingMasquerena;
        private bool normalSummonAttempted;
        private bool curtainActivated;
        private bool curtainOpened;
        private bool soulStacked;
        private bool soulDrawAttempted;
        private readonly HashSet<ClientCard> spentDragoons = new HashSet<ClientCard>();

        public override void OnSpSummoning()
        {
            pendingMasquerena = null;
            base.OnSpSummoning();
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
                normalSummonAttempted = true;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            pendingMasquerena = null;
            base.OnChaining(player, card);
            if (player != 0 || card == null)
                return;
            if (card.IsCode(CardId.DarkMagicalCurtain))
            {
                curtainActivated = true;
                curtainOpened = !normalSummonAttempted;
            }
            if (card.IsCode(CardId.SoulServant) && card.Location == CardLocation.Grave)
                soulDrawAttempted = true;
            if (card.IsCode(CardId.WindwitchGlassBell))
                WindwitchGlassBelleff_used = true;
            if (card.IsCode(CardId.RedEyesDarkDragoon) && Duel.LastChainPlayer == 1)
                spentDragoons.Add(card);
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.SoulServant)
                && link.ActivateLocation != CardLocation.Grave && !Duel.IsCurrentSolvingChainNegated())
                soulStacked = true;
        }

        private bool OpenMainPhase()
        {
            // Free-chain prompts after Curtain and Destruction precede the idle
            // command that can actually perform the next Extra Deck summon.
            return Duel.Player == 0 && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && Duel.CurrentChain.Count == 0 && CurrentTiming == -1;
        }

        private bool CanUseMagician()
        {
            return Bot.GetFaceupMonsters().Concat(Bot.Graveyard).Any(c => c.CurrentCode == CardId.DarkMagician);
        }

        private bool OpeningCircle()
        {
            // Resolve Circle before Curtain so the summon can remove an opposing card.
            return OpenMainPhase() && Card.Location == CardLocation.Hand && Enemy.GetFieldCount() != 0
                && Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCurtain) && UniqueFaceupSpell();
        }

        private bool CurtainEffect()
        {
            return OpenMainPhase() && !DefaultCheckWhetherSpellActivateWillBeNegated(Card)
                && (Bot.HasInHand(CardId.DarkMagician) || Bot.HasInDeck(CardId.DarkMagician))
                && Bot.MonsterZone.Take(5).Any(c => c == null);
        }

        private bool DestructionSummon()
        {
            ClientCard material = Bot.GetFaceupMonsters()
                .Where(c => c.IsCode(CardId.DarkMagician, CardId.ApprenticeLllusionMagician))
                .OrderByDescending(c => c.IsCode(CardId.DarkMagician)).FirstOrDefault();
            // With no Rod or Curtain, a Spell followed by Servant can still reach
            // Destruction's search. Keep Servant if the main route is already live.
            if (material == null && !normalSummonAttempted && !curtainActivated
                && DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.MagiciansRod))
                material = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.PharaohsServant));
            if (material == null || (!DefaultCheckWhetherBotCanSearch() && material.CurrentCode == CardId.DarkMagician))
                return false;
            // c59400890 uses SelectUnselect with HINTMSG_REMOVE, not a FusionMaterial prompt.
            AI.SelectCard(material);
            return true;
        }

        private bool DestructionSearch()
        {
            return DefaultCheckWhetherBotCanSearch() && !DefaultCheckWhetherCardIsNegated(Card);
        }

        private bool MissingStarter()
        {
            return !Bot.HasInHand(CardId.DarkMagicalCurtain) && !Bot.HasInHand(CardId.MagiciansRod)
                && (Bot.HasInDeck(CardId.DarkMagicalCurtain) || Bot.HasInGraveyard(CardId.DarkMagicalCurtain))
                && (Bot.HasInDeck(CardId.DarkMagician) || Bot.HasInHand(CardId.DarkMagician));
        }

        private bool SetSoulServant()
        {
            // A WIND fallback or a failed search can leave the grave draw offline.
            // Set the Quick-Play for the opponent's End Phase and the next natural draw.
            return MissingStarter() && !CanUseMagician() && !Bot.HasInSpellZone(CardId.SoulServant)
                && (!Bot.HasInMonstersZone(CardId.RedEyesDarkDragoon) || Bot.Hand.Count > 1);
        }

        private bool SoulServantEffect()
        {
            if (Duel.Player == 1 && Duel.Phase == DuelPhase.End && Card.Location == CardLocation.SpellZone)
                return Duel.CurrentChain.Count == 0 && !soulStacked && MissingStarter()
                    && !DefaultCheckWhetherSpellActivateWillBeNegated(Card);
            if (!OpenMainPhase() || !DefaultCheckWhetherBotCanDraw() || soulDrawAttempted)
                return false;
            if (Card.Location == CardLocation.Grave)
                return true;
            if (soulStacked || DefaultCheckWhetherSpellActivateWillBeNegated(Card))
                return false;
            // Circle or Upstart can take a stacked Curtain even without a Magician.
            return CanUseMagician() || Bot.HasInHand(CardId.UpstartGoblin)
                || (Bot.HasInHand(CardId.DarkMagicalCircle) && !Bot.HasInSpellZone(CardId.DarkMagicalCircle))
                || (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician)
                    && Bot.HasInExtra(CardId.DarkMagicianOfDestruction));
        }

        private bool MasquerenaSummon()
        {
            var monsters = Bot.GetFaceupMonsters();
            ClientCard rod = monsters.FirstOrDefault(c => c.IsCode(CardId.MagiciansRod));
            ClientCard magician = monsters.FirstOrDefault(c => c.IsCode(CardId.DarkMagicianOfDestruction))
                ?? monsters.FirstOrDefault(c => c.IsCode(CardId.DarkMagician));
            if (rod == null || magician == null || !Bot.HasInHandOrInSpellZone(CardId.GazeOfTimaeus)
                || !Bot.HasInExtra(CardId.LittleKnight))
                return false;
            AI.SelectMaterials(new[] { magician, rod });
            return true;
        }

        private bool PharaohsServantEffect()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Card.Location == CardLocation.Hand)
            {
                if (!OpenMainPhase() || !Bot.Hand.Any(c => c.IsSpell()))
                    return false;
                // With Gaze but no material, dig for a starter and enable the
                // alternate summon first. Keep Gaze in hand for the reveal.
                if (!CanUseMagician() && Bot.HasInHand(CardId.GazeOfTimaeus) && !curtainActivated
                    && Duel.MainPhase.ActivableCards.Any(c => (c.IsCode(CardId.UpstartGoblin)
                        || (c.IsCode(CardId.DarkMagicalCircle) && !Bot.HasInSpellZone(CardId.DarkMagicalCircle)))
                        && !DefaultSpellWillBeNegated(c)))
                    return false;
                return true;
            }
            if (Card.Location != CardLocation.MonsterZone || Duel.LastChainPlayer == 0)
                return false;
            if (OpenMainPhase() && Bot.HasInHand(CardId.DarkMagicAttack))
                return false;
            // A resolving Normal Spell will leave anyway. Sweep persistent cards and sets.
            return Enemy.GetSpells().Any(c => c.IsFacedown() || c.HasType(CardType.Continuous)
                || c.HasType(CardType.Field) || c.HasType(CardType.Equip) || c.HasType(CardType.Pendulum));
        }

        private bool GazeEffect()
        {
            if (DefaultCheckWhetherSpellActivateWillBeNegated(Card) || !CanUseMagician())
                return false;
            ChainInfo latest = Duel.CurrentChainInfo.LastOrDefault();
            if (latest != null && latest.ActivatePlayer == 0)
            {
                // Reveal Gaze for the hand effect, then chain that same Quick-Play.
                return latest.IsActivateCode(CardId.PharaohsServant) && latest.ActivateLocation == CardLocation.Hand;
            }
            if (Util.IsChainTarget(Card) || Duel.ChainTargets.Any(c => c.Controller == 0
                && c.CurrentCode == CardId.DarkMagician))
                return true;
            if (Duel.Player == 0)
                return OpenMainPhase();
            // The first Dragoon can negate before the set Gaze spends the Servant.
            return Duel.CurrentChain.Count == 0 && (!Bot.HasInMonstersZone(CardId.RedEyesDarkDragoon)
                || spentDragoons.Count > 0 || Duel.Phase == DuelPhase.BattleStart || Duel.Phase == DuelPhase.End);
        }

        private bool SetGaze()
        {
            return !Bot.HasInSpellZone(CardId.GazeOfTimaeus) && !Bot.HasInHand(CardId.PharaohsServant)
                && (CanUseMagician() || Bot.HasInSpellZone(CardId.MagicianNavigation)
                    || Bot.HasInSpellZone(CardId.EternalSoul));
        }

        private bool DragoonEffect()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Duel.CurrentChain.Count != 0)
                return Duel.LastChainPlayer == 1 && Bot.Hand.Count > 0
                    && ActivateDescription != Util.GetStringId(CardId.RedEyesDarkDragoon, 0);
            return OpenMainPhase() && Enemy.GetMonsterCount() > 0
                && ActivateDescription != Util.GetStringId(CardId.RedEyesDarkDragoon, 1);
        }

        private bool MasquerenaEffect()
        {
            if (Duel.Player != 1 || DefaultCheckWhetherCardIsNegated(Card)
                || !Bot.HasInExtra(CardId.LittleKnight) || Duel.LastChainPlayer == 0)
                return false;
            bool threatened = Util.IsChainTarget(Card);
            if (!threatened && Util.GetBestEnemyCard(false, true) == null)
                return false;
            return Bot.GetFaceupMonsters().Any(c => c != Card && (spentDragoons.Contains(c)
                || c.IsCode(CardId.MagiciansRod, CardId.ApprenticeLllusionMagician)
                || (c.IsCode(CardId.PharaohsServant) && (!Bot.HasInSpellZone(CardId.GazeOfTimaeus) || threatened))
                || (c.IsCode(CardId.RedEyesDarkDragoon) && Bot.GetHandCount() == 0)));
        }

        private bool LittleKnightSummon()
        {
            // Recover from a stopped search without spending a live Gaze target.
            if (Duel.Phase != DuelPhase.Main2 && Util.GetProblematicEnemyMonster(0, true) == null
                && Util.GetProblematicEnemySpell() == null)
                return false;
            if (Util.GetBestEnemyCard(false, true) == null)
                return false;
            var monsters = Bot.GetFaceupMonsters();
            ClientCard first = monsters.FirstOrDefault(c => c.IsCode(CardId.ApprenticeWitchling,
                CardId.Masquerena, CardId.VentriloauistsClaraAndLucika))
                ?? monsters.FirstOrDefault(c => c.IsCode(CardId.DarkMagicianOfDestruction)
                    && !Bot.HasInHandOrInSpellZone(CardId.GazeOfTimaeus));
            ClientCard other = monsters.FirstOrDefault(c => c.IsCode(CardId.MagiciansRod, CardId.ApprenticeLllusionMagician));
            if (first == null || other == null)
                return false;
            AI.SelectMaterials(new[] { first, other });
            return true;
        }

        private bool LittleKnightEffect()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.LittleKnight, 1)
                || (ActivateDescription == -1 && Duel.LastChainPlayer == 1))
            {
                return Duel.LastChainPlayer == 1
                    && Enemy.GetFaceupMonsters().Any(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget());
            }
            return Util.GetBestEnemyCard(false, true) != null || Enemy.Graveyard.Count > 0;
        }

        // All the following costs, targets and resolution prompts are single-card choices.
        // Prefer a Deck copy to a card in hand when Curtain offers both.
        private static ClientCard Prefer(IEnumerable<ClientCard> cards, params int[] ids)
        {
            foreach (int id in ids)
            {
                ClientCard card = cards.FirstOrDefault(c => c.IsCode(id));
                if (card != null)
                    return card;
            }
            return cards.FirstOrDefault();
        }

        private ClientCard SearchMagicianCard(IList<ClientCard> cards, int source)
        {
            var order = new List<int>();
            bool rodAvailable = Bot.HasInHandOrHasInMonstersZone(CardId.MagiciansRod);
            // A Gaze just set by Servant cannot be activated this turn.
            bool haveGaze = Bot.HasInHand(CardId.GazeOfTimaeus)
                || (Bot.HasInSpellZone(CardId.GazeOfTimaeus) && !Bot.HasInMonstersZone(CardId.PharaohsServant));
            if (source == CardId.DarkMagicianOfDestruction && !normalSummonAttempted && !rodAvailable)
                order.Add(CardId.MagiciansRod);
            if (!curtainActivated && !Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCurtain)
                && (Bot.HasInHand(CardId.DarkMagician) || Bot.HasInDeck(CardId.DarkMagician)))
                order.Add(CardId.DarkMagicalCurtain);
            if (!haveGaze && (source == CardId.DarkMagicalCurtain || CanUseMagician()))
                order.Add(CardId.GazeOfTimaeus);
            if (!Bot.HasInHandOrInSpellZone(CardId.SoulServant) && !soulStacked && !soulDrawAttempted
                && !Bot.HasInHandOrHasInMonstersZone(CardId.PharaohsServant))
                order.Add(CardId.SoulServant);
            if (!Bot.HasInHandOrHasInMonstersZone(CardId.PharaohsServant))
                order.Add(CardId.PharaohsServant);
            if (!haveGaze)
                order.Add(CardId.GazeOfTimaeus);
            if (!Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCircle))
                order.Add(CardId.DarkMagicalCircle);
            if (Bot.HasInHand(CardId.DarkMagician) && !Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation))
                order.Add(CardId.MagicianNavigation);
            if (!Bot.HasInHandOrInSpellZone(CardId.EternalSoul))
                order.Add(CardId.EternalSoul);
            order.AddRange(new[] { CardId.LllusionMagic, CardId.MagicianNavigation, CardId.DarkMagicAttack });
            return Prefer(cards, order.ToArray());
        }

        private ClientCard StackSoulServant(IList<ClientCard> cards)
        {
            var pool = cards.Where(c => c.Location == CardLocation.Deck || c.Location == CardLocation.Grave)
                .OrderByDescending(c => c.Location == CardLocation.Deck);
            if (!curtainActivated && (!CanUseMagician() || Duel.Player == 1
                || (Bot.HasInMonstersZone(CardId.PharaohsServant) && MissingStarter())))
                return Prefer(pool, CardId.DarkMagicalCurtain, CardId.MagiciansRod, CardId.GazeOfTimaeus, CardId.DarkMagicalCircle);
            if (!Bot.HasInHandOrInSpellZone(CardId.GazeOfTimaeus))
                return Prefer(pool, CardId.GazeOfTimaeus, CardId.PharaohsServant, CardId.DarkMagicalCircle);
            if (!Bot.HasInHandOrHasInMonstersZone(CardId.PharaohsServant))
                return Prefer(pool, CardId.PharaohsServant, CardId.MagiciansRod, CardId.DarkMagicalCircle);
            return Prefer(pool, CardId.DarkMagicalCircle, CardId.EternalSoul, CardId.DarkMagicAttack);
        }

        private ClientCard DiscardCost(IList<ClientCard> cards)
        {
            return cards.OrderByDescending(c => Bot.Hand.Count(hand => hand.IsCode(c.Id)) > 1)
                .ThenByDescending(c => c.IsCode(CardId.DarkMagician, CardId.SoulServant, CardId.MagicianNavigation))
                .ThenBy(c => c.IsCode(CardId.GazeOfTimaeus, CardId.DarkMagicalCurtain, CardId.AshBlossom))
                .FirstOrDefault();
        }

        private ClientCard MasquerenaMaterial(IList<ClientCard> cards)
        {
            return cards.OrderByDescending(c => c.IsCode(CardId.Masquerena))
                .ThenByDescending(c => spentDragoons.Contains(c))
                .ThenByDescending(c => c.IsCode(CardId.MagiciansRod, CardId.ApprenticeLllusionMagician))
                .ThenBy(c => c.IsCode(CardId.PharaohsServant)).FirstOrDefault();
        }

        private ClientCard ResolveMagicianCard(ChainInfo link, IList<ClientCard> cards, int hint)
        {
            if (link.IsActivateCode(CardId.DarkMagicalCurtain) && hint == HintMsg.SpSummon)
                return Prefer(cards.OrderByDescending(c => c.Location == CardLocation.Deck),
                    CardId.DarkMagician, CardId.ApprenticeLllusionMagician, CardId.PharaohsServant);
            if (link.ActivatePlayer != 0)
                return null;
            if (link.IsActivateCode(CardId.EternalSoul) && hint == HintMsg.SpSummon)
                return Prefer(cards.OrderByDescending(c => c.Location == CardLocation.Grave),
                    CardId.DarkMagicianTheDragonKnight, CardId.PharaohsServant, CardId.DarkMagician);
            if (link.IsActivateCode(CardId.EternalSoul) && hint == HintMsg.AddToHand)
                return Prefer(cards, CardId.DarkMagicAttack);
            if (link.IsActivateCode(CardId.WindwitchIceBell) && hint == HintMsg.SpSummon)
                return Prefer(cards, CardId.WindwitchGlassBell, CardId.WindwitchSnowBell);
            if (link.IsActivateCode(CardId.WindwitchGlassBell) && hint == HintMsg.AddToHand)
                return Bot.HasInMonstersZone(CardId.WindwitchIceBell) && !Bot.HasInHand(CardId.WindwitchSnowBell)
                    ? Prefer(cards, CardId.WindwitchSnowBell, CardId.WindwitchIceBell)
                    : Prefer(cards, CardId.WindwitchIceBell, CardId.WindwitchSnowBell);
            if (link.IsActivateCode(CardId.WindwitchWinterBell) && hint == HintMsg.SpSummon)
                return Prefer(cards, CardId.ApprenticeLllusionMagician, CardId.DarkMagician,
                    CardId.PharaohsServant, CardId.WindwitchGlassBell);
            if (link.IsActivateCode(CardId.MagicianNavigation) && hint == HintMsg.SpSummon)
                return Prefer(cards, CardId.ApprenticeLllusionMagician, CardId.DarkMagician,
                    CardId.PharaohsServant, CardId.MagicianOfLllusion);
            if (hint == HintMsg.AddToHand && link.IsActivateCode(CardId.MagiciansRod, CardId.DarkMagicalCurtain,
                CardId.DarkMagicianOfDestruction, CardId.DarkMagicalCircle))
                return SearchMagicianCard(cards, link.ActivateId);
            if (link.IsActivateCode(CardId.SoulServant) && link.ActivateLocation != CardLocation.Grave
                && hint == Util.GetStringId(CardId.SoulServant, 2))
                return StackSoulServant(cards);
            if (link.IsActivateCode(CardId.PharaohsServant) && hint == HintMsg.Set)
                return Prefer(cards, CardId.GazeOfTimaeus, CardId.EternalSoul, CardId.DarkMagicalCircle);
            if (link.IsActivateCode(CardId.GazeOfTimaeus) && hint == HintMsg.SpSummon)
                return Prefer(cards, CardId.RedEyesDarkDragoon, CardId.DarkMagicianTheDragonKnight);
            if (link.IsActivateCode(CardId.RedEyesDarkDragoon) && hint == HintMsg.Destroy)
                return cards.OrderByDescending(c => c.IsFaceup() && (c.Data?.Attack ?? 0) >= Enemy.LifePoints)
                    .ThenByDescending(c => c.IsFloodgate()).ThenByDescending(c => c.Attack).FirstOrDefault();
            if (link.IsActivateCode(CardId.Masquerena))
            {
                if (hint == HintMsg.SpSummon)
                {
                    ClientCard choice = Prefer(cards, CardId.LittleKnight);
                    // At CL1 the engine may end the chain before it sends the
                    // two Link material choices. Bind those to this exact I:P.
                    if (choice.IsCode(CardId.LittleKnight) && Duel.SolvingChainIndex == 1)
                        pendingMasquerena = link.RelatedCard;
                    return choice;
                }
                if (hint == HintMsg.LinkMaterial)
                    return MasquerenaMaterial(cards);
            }
            return null;
        }

        private ClientCard ActivationChoice(ClientCard chain, IList<ClientCard> cards, int hint)
        {
            if (chain.IsCode(CardId.WindwitchWinterBell) && hint == HintMsg.Target)
                return cards.OrderByDescending(c => c.Level).First();
            if (chain.IsCode(CardId.OddEyesWingDragon, CardId.ClearWingFastDragon) && hint == HintMsg.Disable)
                return cards.OrderByDescending(c => Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1
                    && link.RelatedCard == c)).ThenByDescending(c => c.IsFloodgate())
                    .ThenByDescending(c => c.Attack).First();
            if (chain.IsCode(CardId.PharaohsServant) && hint == HintMsg.Confirm)
                return Prefer(cards, CardId.GazeOfTimaeus, CardId.SoulServant);
            if (chain.IsCode(CardId.RedEyesDarkDragoon, CardId.PharaohsServant) && hint == HintMsg.Discard)
                return DiscardCost(cards);
            if (chain.IsCode(CardId.GazeOfTimaeus) && hint == HintMsg.ToDeck)
                return cards.OrderByDescending(c => Util.IsChainTarget(c))
                    .ThenByDescending(c => c.Location == CardLocation.Grave)
                    .ThenByDescending(c => c.IsCode(CardId.DarkMagicianOfDestruction))
                    .ThenByDescending(c => c.IsCode(CardId.DarkMagician)).FirstOrDefault();
            if (chain.IsCode(CardId.LittleKnight, CardId.DarkMagicalCircle) && hint == HintMsg.Remove)
            {
                // S:P asks first for an ally, then for a different monster.
                var enemies = cards.Where(c => c.Controller == 1);
                return enemies.OrderByDescending(c => c.IsOnField())
                    .ThenByDescending(c => c.IsFloodgate()).ThenByDescending(c => c.Attack).FirstOrDefault()
                    ?? cards.OrderByDescending(c => Util.IsChainTarget(c))
                        .ThenByDescending(c => c.IsCode(CardId.LittleKnight)).FirstOrDefault();
            }
            return null;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            ChainInfo resolving = Duel.GetCurrentSolvingChainInfo();
            if (pendingMasquerena != null && resolving == null)
            {
                if (Duel.CurrentChain.Count == 0 && Duel.Player == 1 && hint == HintMsg.LinkMaterial
                    && min <= 1 && max == 1 && cards.Count > 0 && Bot.GetFaceupMonsters().Contains(pendingMasquerena))
                    return new[] { MasquerenaMaterial(cards) };
                pendingMasquerena = null;
            }
            if (resolving != null && resolving.ActivatePlayer == 0 && resolving.IsActivateCode(CardId.LllusionMagic)
                && hint == HintMsg.AddToHand && min == 1 && cards.Count > 0)
                return cards.Distinct().OrderByDescending(c => c.IsCode(CardId.DarkMagician))
                    .ThenByDescending(c => c.Location == CardLocation.Deck).Take(max).ToList();
            if (min <= 1 && max == 1 && cards.Count > 0)
            {
                ClientCard chain = Duel.GetCurrentChainCard();
                ClientCard choice = null;
                if (resolving != null)
                    choice = ResolveMagicianCard(resolving, cards, hint);
                else if (chain != null && chain.Controller == 0)
                    choice = ActivationChoice(chain, cards, hint);
                if (choice != null)
                    return new[] { choice };
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ClientCard chain = Duel.GetCurrentChainCard();
            if (chain != null && chain.Controller == 0 && chain.IsCode(CardId.EternalSoul))
            {
                int summon = options.IndexOf(Util.GetStringId(CardId.EternalSoul, 1));
                int search = options.IndexOf(Util.GetStringId(CardId.EternalSoul, 2));
                if (summon >= 0)
                    return summon;
                if (search >= 0)
                    return search;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.DarkMagicalCircle)
                && desc == Util.GetStringId(CardId.DarkMagicalCircle, 0))
                return DefaultCheckWhetherBotCanSearch();
            if (link != null && link.IsActivateCode(CardId.DarkMagicalCurtain))
            {
                if (desc == Util.GetStringId(CardId.DarkMagicalCurtain, 1))
                    return true;
                if (desc == Util.GetStringId(CardId.DarkMagicalCurtain, 2))
                    return DefaultCheckWhetherBotCanSearch();
            }
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.PharaohsServant)
                && desc == Util.GetStringId(CardId.PharaohsServant, 2))
                return Bot.GetSpellCountWithoutField() < 5;
            return base.OnSelectYesNo(desc);
        }


        private void EternalSoulSelect()
        {
            AI.SelectPosition(CardPosition.FaceUpAttack);
            /*
            if (Enemy.HasInMonstersZone(CardId.MekkKnightMorningStar))
            {
                int MekkKnightZone = 0;
                int BotZone = 0;
                for (int i = 0; i <= 6; i++)
                {
                    if (Enemy.MonsterZone[i] != null && Enemy.MonsterZone[i].IsCode(CardId.MekkKnightMorningStar))
                    {
                        MekkKnightZone = i;
                        break;
                    }
                }
                if (Bot.MonsterZone[GetReverseColumnMainZone(MekkKnightZone)] == null)
                {
                    BotZone = GetReverseColumnMainZone(MekkKnightZone);
                    AI.SelectPlace(ReverseZoneTo16bit(BotZone));
                }
                else
                {
                    for (int i = 0; i <= 6; i++)
                    {
                        if (!NoJackKnightColumn(i))
                        {
                            if (Bot.MonsterZone[GetReverseColumnMainZone(i)] == null)
                            {
                                AI.SelectPlace(ReverseZoneTo16bit(GetReverseColumnMainZone(i)));
                                break;
                            }
                        }
                    }
                }                
                Logger.DebugWriteLine("******************MekkKnightMorningStar");
            }
            else
            {
                for (int i = 0; i <= 6; i++)
                {
                    if (!NoJackKnightColumn(i))
                    {
                        if (Bot.MonsterZone[GetReverseColumnMainZone(i)] == null)
                        {
                            AI.SelectPlace(ReverseZoneTo16bit(GetReverseColumnMainZone(i)));
                            break;
                        } 
                    }
                }
            }
            */
        }
        bool Secret_used = false;
        bool plan_A = false;
        bool plan_C = false;
        bool maxxc_used = false;
        bool lockbird_used = false;
        bool WindwitchGlassBelleff_used = false;
        int ApprenticeLllusionMagician_count = 0;
        bool Spellbook_summon = false;
        bool Rod_summon = false;
        bool GlassBell_summon = false;
        bool soul_used = false;
        bool big_attack = false;
        bool big_attack_used = false;
        bool CrystalWingSynchroDragon_used = false;
        public override void OnNewPhase()
        {
            pendingMasquerena = null;
            //Util.UpdateLinkedZone();
            //Logger.DebugWriteLine("Zones.CheckLinkedPointZones= " + Zones.CheckLinkedPointZones);
            //Logger.DebugWriteLine("Zones.CheckMutualEnemyZoneCount= " + Zones.CheckMutualEnemyZoneCount);
            plan_C = false;
            ApprenticeLllusionMagician_count = 0;
            foreach (ClientCard count in Bot.GetMonsters())
            {
                if (count.IsCode(CardId.ApprenticeLllusionMagician) && count.IsFaceup())
                    ApprenticeLllusionMagician_count++;
            }
            foreach (ClientCard dangerous in Enemy.GetFaceupMonsters())
            {
                if (dangerous != null && dangerous.IsShouldNotBeTarget() && dangerous.Attack > 2500 &&
                    !Bot.HasInHandOrHasInMonstersZone(CardId.ApprenticeLllusionMagician))
                {
                    plan_C = true;
                    Logger.DebugWriteLine("*********dangerous = " + dangerous.Id);
                }
            }
            if (Bot.HasInHand(CardId.SpellbookMagicianOfProphecy) &&
              Bot.HasInHand(CardId.MagiciansRod) &&
              Bot.HasInHand(CardId.WindwitchGlassBell))
            {
                if (Bot.HasInHand(CardId.SpellbookOfKnowledge) ||
                    Bot.HasInHand(CardId.WonderWand))
                    Rod_summon = true;
                else
                    Spellbook_summon = true;
            }
            else if
                 (Bot.HasInHand(CardId.SpellbookMagicianOfProphecy) &&
                 Bot.HasInHand(CardId.MagiciansRod))
            {
                if (Bot.HasInSpellZone(CardId.EternalSoul) &&
                    !(Bot.HasInHand(CardId.DarkMagician) || Bot.HasInHand(CardId.DarkMagician)))
                    Rod_summon = true;
                else if (Bot.HasInHand(CardId.SpellbookOfKnowledge) ||
                    Bot.HasInHand(CardId.WonderWand))
                    Rod_summon = true;
                else
                    Spellbook_summon = true;
            }
            else if
                  (Bot.HasInHand(CardId.SpellbookMagicianOfProphecy) &&
                 Bot.HasInHand(CardId.WindwitchGlassBell))
            {
                if (plan_A)
                    Rod_summon = true;
                else
                    GlassBell_summon = true;
            }
            else if
                  (Bot.HasInHand(CardId.MagiciansRod) &&
                 Bot.HasInHand(CardId.WindwitchGlassBell))
            {
                if (plan_A)
                    Rod_summon = true;
                else
                    GlassBell_summon = true;
            }
            else
            {
                Spellbook_summon = true;
                Rod_summon = true;
                GlassBell_summon = true;
            }
            base.OnNewPhase();
        }
        public override void OnNewTurn()
        {
            pendingMasquerena = null;
            normalSummonAttempted = false;
            curtainActivated = false;
            curtainOpened = false;
            soulStacked = false;
            soulDrawAttempted = false;
            spentDragoons.Clear();
            CrystalWingSynchroDragon_used = false;
            Secret_used = false;
            maxxc_used = false;
            lockbird_used = false;
            WindwitchGlassBelleff_used = false;
            Spellbook_summon = false;
            Rod_summon = false;
            GlassBell_summon = false;
            big_attack = false;
            big_attack_used = false;
            soul_used = false;
            base.OnNewTurn();
        }
        public int GetTotalATK(IList<ClientCard> list)
        {

            int atk = 0;
            foreach (ClientCard c in list)
            {
                if (c == null) continue;
                atk += c.Attack;
            }
            return atk;
        }

        private bool WindwitchIceBelleff()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return true; // Damage trigger has no summon or search prompt.
            if (Card.Location != CardLocation.Hand || lockbird_used || maxxc_used || WindwitchGlassBelleff_used
                || Enemy.HasInMonstersZone(CardId.ElShaddollWinda, true, faceUp: true))
                return false;
            AI.SelectPosition(CardPosition.FaceUpDefence);
            return true;
        }

        private bool WindwitchGlassBelleff()
        {
            return DefaultCheckWhetherBotCanSearch() && !DefaultCheckWhetherCardIsNegated(Card);
        }

        private bool WindwitchSnowBellsp()
        {
            if (maxxc_used) return false;
            if (Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
                Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
            {
                AI.SelectPosition(CardPosition.FaceUpDefence);
                return true;
            }
            return false;
        }

        private bool WindwitchWinterBellsp()
        {
            if (maxxc_used) return false;
            if (Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
                 Bot.HasInMonstersZone(CardId.WindwitchGlassBell) &&
                 Bot.HasInMonstersZone(CardId.WindwitchSnowBell))
            {
                //AI.SelectPlace(Zones.z5, Zones.ExtraMonsterZones);
                AI.SelectMaterials(new[] { CardId.WindwitchIceBell, CardId.WindwitchGlassBell });
                AI.SelectPosition(CardPosition.FaceUpAttack);
                return true;
            }

            return false;
        }

        private bool WindwitchWinterBelleff()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                return true;
            return !maxxc_used && Bot.Hand.Any(c => c.IsCode(CardId.DarkMagician, CardId.PharaohsServant,
                CardId.ApprenticeLllusionMagician, CardId.WindwitchGlassBell));
        }

        private bool ClearWingFastDragonsp()
        {
            if (Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
                Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
            {

                AI.SelectPosition(CardPosition.FaceUpAttack);
                return true;
            }

            return false;
        }

        private bool ClearWingFastDragoneff()
        {
            if (ActivateDescription == Util.GetStringId(CardId.ClearWingFastDragon, 2))
                return Bot.GetSpellCountWithoutField() < 4;
            if (Card.Location != CardLocation.MonsterZone || DefaultCheckWhetherCardIsNegated(Card))
                return false;
            return Duel.LastChainPlayer == 1 || Duel.Player == 0 || Enemy.BattlingMonster != null
                || Duel.Phase == DuelPhase.BattleStart || Util.IsChainTarget(Card);
        }

        private bool CrystalWingSynchroDragonsp()
        {
            if (Bot.HasInMonstersZone(CardId.WindwitchSnowBell) && Bot.HasInMonstersZone(CardId.WindwitchWinterBell))
            {
                //AI.SelectPlace(Zones.z5, Zones.ExtraMonsterZones);
                AI.SelectMaterials(new[] { CardId.WindwitchSnowBell, CardId.WindwitchWinterBell });
                plan_A = true;
                return true;
            }
            return false;
        }

        /* private bool GrinderGolemeff()
         {

             if (plan_A) return false;
             AI.SelectPosition(CardPosition.FaceUpDefence);
             if (Bot.GetMonstersExtraZoneCount() == 0)
                 return true;
             if (Bot.HasInMonstersZone(CardId.AkashicMagician) ||
                 Bot.HasInMonstersZone(CardId.SecurityDragon))
                 return true;
             return false;
         }*/

        /*  private bool Linkuribohsp()
          {
              if (Bot.HasInMonstersZone(CardId.GrinderGolem + 1))
              {
                  AI.SelectCard(CardId.GrinderGolem + 1);
                  return true;
              }
              return false;
          }

          private bool LinkSpidersp()
          {
              if(Bot.HasInMonstersZone(CardId.GrinderGolem+1))
              {
                  AI.SelectCard(CardId.GrinderGolem + 1);
                  return true;
              }
              return false;
          }*/

        private bool ChooseRankSevenMaterials()
        {
            var pair = Bot.GetFaceupMonsters().Where(c => c.Level == 7
                && !(c.IsCode(CardId.PharaohsServant) && Bot.HasInSpellZone(CardId.GazeOfTimaeus)))
                .OrderByDescending(c => c.IsCode(CardId.DarkMagician)).ThenBy(c => c.Attack).Take(2).ToList();
            if (pair.Count != 2)
                return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private bool OddEyesAbsoluteDragonsp()
        {
            return plan_C && ChooseRankSevenMaterials();
        }

        private bool OddEyesAbsoluteDragoneff()
        {
            if (Card.Location == CardLocation.MonsterZone)
                return Duel.Player == 1 && !DefaultCheckWhetherCardIsNegated(Card);
            if (Card.Location != CardLocation.Grave || !Bot.HasInExtra(CardId.OddEyesWingDragon))
                return false;
            AI.SelectCard(CardId.OddEyesWingDragon);
            return true;
        }

        private bool OddEyesWingEffect()
        {
            if (ActivateDescription == Util.GetStringId(CardId.OddEyesWingDragon, 3))
                return true;
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Card.Location == CardLocation.SpellZone)
                return Bot.BattlingMonster != null && Enemy.BattlingMonster != null;
            return Card.Location == CardLocation.MonsterZone && Enemy.GetFaceupMonsters().Count > 0;
        }

        private bool SolemnStrikeeff()
        {
            if (Bot.LifePoints <= 1500 || DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Duel.CurrentChain.Count != 0)
                return Duel.LastChainPlayer == 1;
            return Duel.LastSummonPlayer == 1 && !DefaultOnlyHorusSpSummoning();
        }

        private bool ChainEnemy()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Util.GetLastChainCard() != null &&
                Util.GetLastChainCard().IsCode(CardId.UpstartGoblin))
                return false;
            return Duel.LastChainPlayer == 1;
        }

        private bool CrystalWingSynchroDragoneff()
        {
            if (Duel.LastChainPlayer == 1)
            {
                CrystalWingSynchroDragon_used = true;
                return true;
            }
            return false;
        }

        private bool MaxxCeff()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            return Duel.Player == 1;
        }
        /*
        private bool Scapegoatset()
        {
            if (Bot.HasInSpellZone(CardId.Scapegoat)) return false;
            return (Bot.GetMonsterCount() - Bot.GetMonstersExtraZoneCount()) < 2;
        }

        public bool Scapegoateff()
        {
            if (Duel.Player == 0) return false;           
            if (DefaultOnBecomeTarget() && !Enemy.HasInMonstersZone(CardId.UltimateConductorTytanno))
            {
                Logger.DebugWriteLine("*************************sheepeff");
                return true;
            }
            if (Bot.HasInMonstersZone(CardId.CrystalWingSynchroDragon)) return false;     
            if(Duel.Phase == DuelPhase.End)
            {
                Logger.DebugWriteLine("*************************sheepeff");
                return true;
            }
            if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
            {
                
                int total_atk = 0;
                List<ClientCard> enemy_monster = Enemy.GetMonsters();
                foreach (ClientCard m in enemy_monster)
                {
                    if (m.IsAttack() && !m.Attacked) total_atk += m.Attack;
                }
                if (total_atk >= Bot.LifePoints && !Enemy.HasInMonstersZone(CardId.UltimateConductorTytanno)) return true;
            }
            return false;
        }
        
        private bool Hidarumasp()
        {
            if (!Bot.HasInMonstersZone(CardId.Scapegoat + 1)) return false;
            if(Bot.MonsterZone[5]==null)
            {
                AI.SelectCard(new[] { CardId.Scapegoat + 1, CardId.Scapegoat + 1 });               
                return true;
            }
            if (Bot.MonsterZone[6] == null)
            {
                AI.SelectCard(new[] { CardId.Scapegoat + 1, CardId.Scapegoat + 1 });                
                return true;
            }
            return false;

        }

        private bool Linkuribohsp()
        {
            foreach (ClientCard c in Bot.GetMonsters())
            {
                if (!c.IsCode(CardId.WindwitchSnowBell) && c.Level == 1 && !c.IsCode(CardId.LinkSpider) && !c.IsCode(CardId.Linkuriboh))
                {
                    AI.SelectCard(c);
                    return true;
                }
            }
            return false;
        }


        private bool Linkuriboheff()
        {
            if (Duel.LastChainPlayer == 0 && Util.GetLastChainCard().IsCode(CardId.Linkuriboh)) return false;
            if (Bot.HasInMonstersZone(CardId.WindwitchSnowBell)) return false;
            return true;
        }
        private bool BorreloadDragonsp()
        {
            if(Bot.HasInMonstersZone(CardId.Hidaruma)&&
                Bot.HasInMonstersZone(CardId.Linkuriboh))
            {
                AI.SelectCard(new[] { CardId.Hidaruma, CardId.Linkuriboh, CardId.LinkSpider ,CardId.Linkuriboh});
                return true;
            }
            
            return false;
        }

       
        private bool BorreloadDragoneff()
        {
            if (ActivateDescription == -1)
            {
                ClientCard enemy_monster = Enemy.BattlingMonster;
                if (enemy_monster != null && enemy_monster.HasPosition(CardPosition.Attack))
                {
                    return enemy_monster.Attack > 2000;
                }
                return true;
            };
            ClientCard BestEnemy = Util.GetBestEnemyMonster(true,true);            
            if (BestEnemy == null || BestEnemy.HasPosition(CardPosition.FaceDown)) return false;
            AI.SelectCard(BestEnemy);
            return true;  
        }*/
        private bool EternalSoulset()
        {
            if (Bot.GetHandCount() > 6) return true;
            if (!Bot.HasInSpellZone(CardId.EternalSoul))
                return true;
            return false;
        }

        private bool EternalSouleff()
        {
            List<ClientCard> magician = Bot.Graveyard.Where(c => c.CurrentCode == CardId.DarkMagician && c.IsCanRevive()).ToList();
            bool hasMagician = Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.CurrentCode == CardId.DarkMagician);
            if (Util.IsChainTarget(Card) && Bot.GetMonsterCount() == 0)
            {
                AI.SelectYesNo(false);
                return true;
            }
            if (Util.ChainCountPlayer(0) > 0) return false;

            if (Card.IsFacedown() && Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1
                && link.IsActivateCode(CardId.HarpiesFeatherDuster)))
                return false;

            if (Card.IsFacedown() && Duel.ChainTargets.Any(target => target.Controller == 0
                && target.Location == CardLocation.MonsterZone && target.IsFaceup() && target.CurrentCode == CardId.DarkMagician))
            {
                AI.SelectYesNo(false);
                return true;
            }

            if (Card.IsFacedown() && hasMagician && Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1
                && link.IsActivateCode(CardId.DarkHole)))
            {
                AI.SelectYesNo(false);
                return true;
            }
            if (magician.Any(c => c.IsCode(CardId.DarkMagicianTheDragonKnight)) &&
                !Bot.HasInMonstersZone(CardId.DarkMagicianTheDragonKnight) && !plan_C)
            {
                EternalSoulSelect();
                return true;
            }
            if (Duel.Player == 1 && Bot.HasInSpellZone(CardId.DarkMagicalCircle, true, true)
                && (magician.Count > 0 || Bot.HasInHand(CardId.DarkMagician)) && Util.GetBestEnemyCard(false, true) != null)
            {
                soul_used = true;
                EternalSoulSelect();
                return true;
            }
            if (Duel.Player == 1 && Duel.Phase == DuelPhase.BattleStart && Enemy.GetMonsterCount() > 0)
            {
                if (Card.IsFacedown() && Bot.HasInMonstersZone(CardId.VentriloauistsClaraAndLucika))
                {
                    AI.SelectYesNo(false);
                    return true;
                }
                if (Card.IsFacedown() && hasMagician)
                {
                    AI.SelectYesNo(false);
                    return true;
                }
                if (magician.Count > 0)
                {
                    soul_used = true;
                    EternalSoulSelect();
                    return true;
                }
                if (Bot.HasInHand(CardId.DarkMagician))
                {
                    soul_used = true;
                    EternalSoulSelect();
                    return true;
                }
            }
            if (Duel.Player == 0 && Duel.Phase == DuelPhase.Main1)
            {
                if (magician.Count == 0 && !Bot.HasInHand(CardId.DarkMagician) && hasMagician
                    && Enemy.GetSpellCount() > 0 && Bot.HasInDeck(CardId.DarkMagicAttack)
                    && DefaultCheckWhetherBotCanSearch())
                    return true;
                if (Bot.HasInHand(CardId.DarkMagicalCircle) && !Bot.HasInSpellZone(CardId.DarkMagicalCircle))
                    return false;
                if (magician.Count > 0)
                {
                    soul_used = true;
                    EternalSoulSelect();
                    return true;
                }
                if (Bot.HasInHand(CardId.DarkMagician))
                {
                    soul_used = true;
                    EternalSoulSelect();
                    return true;
                }
            }
            if (Duel.Phase == DuelPhase.End)
            {
                if (Card.IsFacedown() && Bot.HasInMonstersZone(CardId.VentriloauistsClaraAndLucika))
                {
                    AI.SelectYesNo(false);
                    return true;
                }
                if (magician.Count > 0)
                {
                    soul_used = true;
                    EternalSoulSelect();
                    return true;
                }
                if (Bot.HasInHand(CardId.DarkMagician))
                {
                    soul_used = true;
                    EternalSoulSelect();
                    return true;
                }
                return true;
            }
            return false;
        }

        private bool MagicianNavigationset()
        {
            if (Bot.GetHandCount() > 6) return true;
            if (Bot.HasInSpellZone(CardId.LllusionMagic)) return true;
            if (Bot.HasInHand(CardId.DarkMagician) && !Bot.HasInSpellZone(CardId.MagicianNavigation))
                return true;
            return false;
        }

        private bool MagicianNavigationeff()
        {
            if (Card.Location == CardLocation.Grave)
            {
                ClientCard spell = Duel.GetCurrentChainCard();
                if (spell == null || Duel.LastChainPlayer != 1 || !Enemy.GetSpells().Contains(spell))
                    return false;
                AI.SelectCard(spell);
                return true;
            }
            if (Card.Location != CardLocation.SpellZone || !UniqueFaceupSpell())
                return false;
            bool threatened = Util.IsChainTarget(Card) || (DefaultOnBecomeTarget()
                && !Bot.HasInSpellZone(CardId.EternalSoul, faceUp: true));
            bool banish = Bot.HasInSpellZone(CardId.DarkMagicalCircle, true, true)
                && Util.GetBestEnemyCard(false, true) != null;
            bool deploy = Duel.Player == 0 || (Enemy.GetFieldCount() > 0
                && (Duel.Phase == DuelPhase.BattleStart || Duel.Phase == DuelPhase.End));
            if (!threatened && !banish && !(deploy && !maxxc_used))
                return false;
            AI.SelectPlace(Zones.z0 | Zones.z4);
            return true;
        }

        private bool DarkMagicalCircleeff()
        {
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return Bot.LifePoints <= 4000 || UniqueFaceupSpell();
            return !DefaultCheckWhetherCardIsNegated(Card) && Enemy.GetFieldCount() != 0;
        }

        private bool LllusionMagicset()
        {
            if (Bot.GetMonsterCount() >= 1 &&
                !(Bot.GetMonsterCount() == 1 && Bot.HasInMonstersZone(CardId.CrystalWingSynchroDragon)) &&
                !(Bot.GetMonsterCount() == 1 && Bot.HasInMonstersZone(CardId.ClearWingFastDragon)) &&
                !(Bot.GetMonsterCount() == 1 && Bot.HasInMonstersZone(CardId.VentriloauistsClaraAndLucika)))
                return true;
            return false;
        }
        private bool LllusionMagiceff()
        {
            if (lockbird_used || Duel.LastChainPlayer == 0)
                return false;
            bool recovery = !Bot.HasInHand(CardId.DarkMagician)
                && (Bot.HasInSpellZone(CardId.MagicianNavigation)
                    || (!soul_used && Bot.HasInSpellZone(CardId.EternalSoul)));
            // Keep Servant for Gaze and Dragoon for its negate. Cash in a targeted
            // Rod in response to Veiler or Impermanence so the search can resolve.
            var costs = Bot.GetFaceupMonsters().Where(c => c.IsCode(CardId.MagiciansRod,
                CardId.SpellbookMagicianOfProphecy, CardId.WindwitchGlassBell, CardId.WindwitchIceBell,
                CardId.WindwitchSnowBell, CardId.ApprenticeLllusionMagician, CardId.VentriloauistsClaraAndLucika))
                .Where(c => Util.IsChainTarget(c) || (recovery && (Duel.Player == 1 || OpenMainPhase())))
                .OrderByDescending(c => Util.IsChainTarget(c)).ThenBy(c => c.Attack).ToList();
            if (costs.Count == 0)
                return false;
            AI.SelectCard(costs);
            return true;
        }

        private bool SpellbookMagicianOfProphecyeff()
        {
            Logger.DebugWriteLine("*********Secret_used= " + Secret_used);
            if (Secret_used)
                AI.SelectCard(CardId.SpellbookOfKnowledge);
            else
                AI.SelectCard(CardId.SpellbookOfSecrets, CardId.SpellbookOfKnowledge);
            return true;
        }

        private bool TheEyeOfTimaeuseff()
        {
            //AI.SelectPlace(Zones.z2, 2);
            return true;
        }

        private bool UpstartGoblineff()
        {
            //AI.SelectPlace(Zones.z2, 2);
            return true;
        }
        private bool SpellbookOfSecreteff()
        {
            if (lockbird_used) return false;
            //AI.SelectPlace(Zones.z2, 2);
            Secret_used = true;
            if (Bot.HasInHand(CardId.SpellbookMagicianOfProphecy))
                AI.SelectCard(CardId.SpellbookOfKnowledge);
            else
                AI.SelectCard(CardId.SpellbookMagicianOfProphecy);
            return true;
        }

        private bool SpellbookOfKnowledgeeff()
        {
            int count = 0;
            foreach (ClientCard check in Bot.GetMonsters())
            {
                if (!check.IsCode(CardId.CrystalWingSynchroDragon))
                    count++;
            }
            Logger.DebugWriteLine("%%%%%%%%%%%%%%%%SpellCaster= " + count);
            if (lockbird_used) return false;
            if (Bot.HasInSpellZone(CardId.LllusionMagic) && count < 2)
                return false;
            //AI.SelectPlace(Zones.z2, 2);
            if (Bot.HasInMonstersZone(CardId.SpellbookMagicianOfProphecy) ||
                Bot.HasInMonstersZone(CardId.MagiciansRod) ||
                Bot.HasInMonstersZone(CardId.WindwitchGlassBell) ||
                Bot.HasInMonstersZone(CardId.WindwitchIceBell))
            {
                AI.SelectCard(CardId.SpellbookMagicianOfProphecy, CardId.MagiciansRod, CardId.WindwitchGlassBell);
                return true;
            }
            if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) && Bot.GetSpellCount() < 2 && Duel.Phase == DuelPhase.Main2)
            {
                AI.SelectCard(CardId.ApprenticeLllusionMagician);
                return true;
            }
            if (Bot.HasInMonstersZone(CardId.DarkMagician) &&
                    Bot.HasInSpellZone(CardId.EternalSoul) && Duel.Phase == DuelPhase.Main2)
            {
                AI.SelectCard(CardId.DarkMagician);
                return true;
            }
            return false;
        }

        private bool WonderWandeff()
        {
            if (lockbird_used) return false;
            int count = 0;
            foreach (ClientCard check in Bot.GetMonsters())
            {
                if (!check.IsCode(CardId.CrystalWingSynchroDragon))
                    count++;
            }
            Logger.DebugWriteLine("%%%%%%%%%%%%%%%%SpellCaster= " + count);
            if (Card.Location == CardLocation.Hand)
            {
                if (Bot.HasInSpellZone(CardId.LllusionMagic) && count < 2)
                    return false;
                //AI.SelectPlace(Zones.z2, 2);
                if (Bot.HasInMonstersZone(CardId.SpellbookMagicianOfProphecy) ||
                Bot.HasInMonstersZone(CardId.MagiciansRod) ||
                Bot.HasInMonstersZone(CardId.WindwitchGlassBell) ||
                Bot.HasInMonstersZone(CardId.WindwitchIceBell))
                {
                    AI.SelectCard(
                        CardId.SpellbookMagicianOfProphecy,
                        CardId.MagiciansRod,
                        CardId.WindwitchGlassBell,
                        CardId.WindwitchIceBell
                        );
                    return UniqueFaceupSpell();
                }

                if (Bot.HasInMonstersZone(CardId.DarkMagician) &&
                    Bot.HasInSpellZone(CardId.EternalSoul) && Duel.Phase == DuelPhase.Main2)
                {
                    AI.SelectCard(CardId.DarkMagician);
                    return UniqueFaceupSpell();
                }
                if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) && Bot.GetSpellCount() < 2 && Duel.Phase == DuelPhase.Main2)
                {
                    AI.SelectCard(CardId.ApprenticeLllusionMagician);
                    return UniqueFaceupSpell();
                }
                if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) && Bot.GetHandCount() <= 3 && Duel.Phase == DuelPhase.Main2)
                {
                    AI.SelectCard(CardId.ApprenticeLllusionMagician);
                    return UniqueFaceupSpell();
                }
            }
            else
            {
                if (Duel.Turn != 1)
                {
                    if (Duel.Phase == DuelPhase.Main1 && Enemy.GetSpellCountWithoutField() == 0 &&
                    Util.GetBestEnemyMonster(true, true) == null)
                        return false;
                    if (Duel.Phase == DuelPhase.Main1 && Enemy.GetSpellCountWithoutField() == 0 &&
                        Util.GetBestEnemyMonster().IsFacedown())
                        return true;
                    if (Duel.Phase == DuelPhase.Main1 && Enemy.GetSpellCountWithoutField() == 0 &&
                        Util.GetBestBotMonster(true) != null &&
                        Util.GetBestBotMonster(true).Attack > Util.GetBestEnemyMonster(true).Attack)
                        return false;
                }
                return true;
            }
            return false;
        }

        private bool ApprenticeLllusionMagiciansp()
        {
            if (Bot.GetHandCount() < 2 || (Bot.HasInMonstersZone(CardId.RedEyesDarkDragoon) && Bot.GetHandCount() <= 2))
                return false;
            if (Bot.HasInHand(CardId.DarkMagician) && !Bot.HasInSpellZone(CardId.MagicianNavigation))
            {
                if (Bot.HasInDeck(CardId.DarkMagician))
                {
                    AI.SelectCard(CardId.DarkMagician);
                    AI.SelectPosition(CardPosition.FaceUpAttack);
                    return true;
                }
                return false;
            }
            if ((Bot.HasInHand(CardId.SpellbookOfSecrets) ||
                  Bot.HasInHand(CardId.DarkMagicAttack)))
            {
                AI.SelectPosition(CardPosition.FaceUpAttack);
                AI.SelectCard(CardId.SpellbookOfSecrets, CardId.DarkMagicAttack);
                return true;
            }
            if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician))
                return false;
            int count = 0;
            foreach (ClientCard check in Bot.Hand)
            {
                if (check.IsCode(CardId.WonderWand))
                    count++;
            }
            if (count >= 2)
            {
                AI.SelectPosition(CardPosition.FaceUpAttack);
                AI.SelectCard(CardId.WonderWand);
                return true;
            }
            if(!Bot.HasInHandOrInSpellZone(CardId.EternalSoul) &&
                Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation)&&
                !Bot.HasInHand(CardId.DarkMagician) && Bot.GetHandCount()>2&&
                Bot.GetMonsterCount()==0)
            {
                AI.SelectPosition(CardPosition.FaceUpAttack);
                AI.SelectCard(DiscardCost(Bot.Hand.Where(c => c != Card).ToList()));
                return true;
            }
            if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.DarkMagician))
            {
                if (Bot.HasInHandOrInSpellZone(CardId.LllusionMagic) && Bot.GetMonsterCount() >= 1)
                    return false;
                AI.SelectPosition(CardPosition.FaceUpAttack);
                int Navigation_count = 0;
                foreach (ClientCard Navigation in Bot.Hand)
                {
                    if (Navigation.IsCode(CardId.MagicianNavigation))
                        Navigation_count++;
                }
                if (Navigation_count >= 2)
                {
                    AI.SelectCard(CardId.MagicianNavigation);
                    return true;
                }
                AI.SelectCard(DiscardCost(Bot.Hand.Where(c => c != Card).ToList()));
                return true;
            }
            return false;
        }
        private bool ApprenticeLllusionMagicianeff()
        {
            if (DefaultCheckWhetherCardIsNegated(Card) || Util.ChainContainsCard(CardId.ApprenticeLllusionMagician))
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.ApprenticeLllusionMagician, 0)
                || (Duel.Phase != DuelPhase.DamageCal && ActivateDescription != Util.GetStringId(CardId.ApprenticeLllusionMagician, 1)))
                return DefaultCheckWhetherBotCanSearch();
            if (Bot.BattlingMonster == null || Enemy.BattlingMonster == null)
                return false;
            int own = Bot.BattlingMonster.GetDefensePower();
            int enemy = Enemy.BattlingMonster.GetDefensePower();
            return (own <= enemy && own + 2000 >= enemy)
                || (Duel.Player == 0 && Enemy.BattlingMonster.IsAttack() && own - enemy + 2000 >= Enemy.LifePoints);
        }

        private bool SpellbookMagicianOfProphecysummon()
        {
            //AI.SelectPlace(Zones.z2, 1);
            if (lockbird_used) return false;
            if (Spellbook_summon)
            {
                if (Secret_used)
                    AI.SelectCard(CardId.SpellbookOfKnowledge);
                else
                    AI.SelectCard(CardId.SpellbookOfSecrets, CardId.SpellbookOfKnowledge);
                return true;
            }
            return false;
        }
        private bool MagiciansRodsummon()
        {
            if (!DefaultCheckWhetherBotCanSearch())
                return Bot.HasInHandOrInSpellZone(CardId.GazeOfTimaeus) && CanUseMagician();
            return Rod_summon || Bot.HasInDeck(CardId.DarkMagicalCurtain)
                || Bot.HasInDeck(CardId.SoulServant) || !Bot.HasInHand(CardId.SpellbookMagicianOfProphecy);
        }

        private bool DarkMagicAttackeff()
        {
            //AI.SelectPlace(Zones.z1, 2);
            return Enemy.GetSpellCount() > 0;
        }
        private bool DarkMagicInheritanceeff()
        {
            if (lockbird_used) return false;
            IList<ClientCard> grave = Bot.Graveyard;
            IList<ClientCard> spell = new List<ClientCard>();
            int count = 0;
            foreach (ClientCard check in grave)
            {
                if (Card.HasType(CardType.Spell))
                {
                    spell.Add(check);
                    count++;
                }
            }
            if (count >= 2)
            {
                //AI.SelectPlace(Zones.z2, 2);
                AI.SelectCard(spell);
                if (Bot.HasInHandOrInSpellZone(CardId.EternalSoul) && Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCircle))
                    if (Bot.GetCardCountInDeck(CardId.DarkMagician) >= 2 && !Bot.HasInHandOrInSpellZoneOrInGraveyard(CardId.LllusionMagic))
                    {
                        AI.SelectNextCard(CardId.LllusionMagic);
                        return true;
                    }

                if (Bot.HasInHand(CardId.ApprenticeLllusionMagician) &&
                  (!Bot.HasInHandOrInSpellZone(CardId.EternalSoul) || !Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation)))
                {
                    AI.SelectNextCard(CardId.MagicianNavigation);
                    return true;
                }
                if (Bot.HasInHandOrInSpellZone(CardId.EternalSoul) && !Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.DarkMagician) &&
                    !Bot.HasInHandOrInSpellZoneOrInGraveyard(CardId.LllusionMagic))
                {
                    AI.SelectNextCard(CardId.LllusionMagic);
                    return true;
                }

                if (Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation) &&
                    !Bot.HasInHand(CardId.DarkMagician) &&
                    !Bot.HasInHandOrInSpellZone(CardId.EternalSoul) &&
                    Bot.HasInDeck(CardId.LllusionMagic))
                {
                    AI.SelectNextCard(CardId.LllusionMagic);
                    return true;
                }

                if ((Bot.HasInHandOrInSpellZone(CardId.EternalSoul) || Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation)) &&
                    !Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCircle))
                {
                    AI.SelectNextCard(CardId.DarkMagicalCircle);
                    return true;
                }
                if (Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCircle))
                {
                    if (Bot.HasInGraveyard(CardId.MagicianNavigation))
                    {
                        AI.SelectNextCard(CardId.EternalSoul, CardId.MagicianNavigation, CardId.DarkMagicalCircle);
                    }
                    else
                        AI.SelectNextCard(CardId.EternalSoul, CardId.MagicianNavigation, CardId.DarkMagicalCircle);
                    return true;
                }
                if (Bot.HasInGraveyard(CardId.MagicianNavigation))
                {
                    AI.SelectNextCard(CardId.EternalSoul, CardId.DarkMagicalCircle, CardId.MagicianNavigation);
                }
                else
                    AI.SelectNextCard(CardId.MagicianNavigation, CardId.DarkMagicalCircle, CardId.EternalSoul);
                return true;
            }
            return false;
        }
        private bool MagiciansRodeff()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return DefaultCheckWhetherBotCanSearch();

            // Do not trade the second Gaze target or Dragoon for next turn's Rod.
            if (Card.Location != CardLocation.Grave || Bot.HasInHand(CardId.MagiciansRod))
                return false;
            var costs = Bot.GetFaceupMonsters().Where(c => c.IsCode(CardId.VentriloauistsClaraAndLucika,
                CardId.SpellbookMagicianOfProphecy, CardId.WindwitchGlassBell, CardId.WindwitchIceBell,
                CardId.MagiciansRod, CardId.ApprenticeWitchling)).OrderBy(c => c.Attack).ToList();
            if (costs.Count == 0 || (Bot.GetMonsterCount() == 1 && Duel.Phase != DuelPhase.End))
                return false;
            AI.SelectCard(costs);
            return true;
        }

        private bool WindwitchGlassBellsummonfirst()
        {
            if (Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
                Bot.HasInMonstersZone(CardId.WindwitchSnowBell) &&
                !Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
                return true;
            return false;
        }
        private bool WindwitchGlassBellsummon()
        {
            if (lockbird_used) return false;
            if (!plan_A && (Bot.HasInGraveyard(CardId.WindwitchGlassBell) || Bot.HasInMonstersZone(CardId.WindwitchGlassBell)))
                return false;
            //AI.SelectPlace(Zones.z2, 1);
            if (GlassBell_summon && Bot.HasInMonstersZone(CardId.WindwitchIceBell) &&
                !Bot.HasInMonstersZone(CardId.WindwitchGlassBell))
                return true;
            if (WindwitchGlassBelleff_used) return false;
            if (GlassBell_summon) return true;
            return false;
        }
        private ClientCard BigEyeTarget()
        {
            return Enemy.GetFaceupMonsters().Where(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
                .Where(c => c.Attack >= 2500 || c.IsFloodgate())
                .OrderByDescending(c => c.IsFloodgate()).ThenByDescending(c => c.Attack).FirstOrDefault();
        }

        private bool BigEyesp()
        {
            return !plan_C && BigEyeTarget() != null
                && !Bot.HasInHandOrHasInMonstersZone(CardId.ApprenticeLllusionMagician) && ChooseRankSevenMaterials();
        }

        private bool BigEyeeff()
        {
            ClientCard target = BigEyeTarget();
            if (target == null || DefaultCheckWhetherCardIsNegated(Card))
                return false;
            AI.SelectCard(CardId.DarkMagician);
            AI.SelectNextCard(target);
            return true;
        }

        private bool Dracossacksp()
        {
            return !plan_C && (Util.GetProblematicEnemySpell() != null || Util.IsOneEnemyBetterThanValue(2500, false))
                && !Bot.HasInHandOrHasInMonstersZone(CardId.ApprenticeLllusionMagician) && ChooseRankSevenMaterials();
        }

        private bool Dracossackeff()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Dracossack, 0))
            {
                AI.SelectCard(CardId.DarkMagician);
                return true;
            }
            if (ActivateDescription != Util.GetStringId(CardId.Dracossack, 1)
                || !Bot.HasInMonstersZone(CardId.Dracossack + 1))
                return false;
            ClientCard target = Util.GetBestEnemyCard(false, true);
            if (target != null)
            {
                AI.SelectCard(CardId.Dracossack + 1);
                AI.SelectNextCard(target);
                return true;
            }
            return false;
        }

        private bool ApprenticeWitchlingsp()
        {
            var monsters = Bot.GetFaceupMonsters();
            var rods = monsters.Where(c => c.IsCode(CardId.MagiciansRod)).ToList();
            if (rods.Count >= 2)
            {
                AI.SelectMaterials(rods.Take(2).ToList());
                return true;
            }
            if (rods.Count == 0 || Duel.Phase != DuelPhase.Main2)
                return false;
            var partner = monsters.FirstOrDefault(c => (c.IsCode(CardId.DarkMagician)
                && (Bot.HasInSpellZone(CardId.EternalSoul) || Bot.GetMonsterCount() >= 4))
                || (c.IsCode(CardId.ApprenticeLllusionMagician)
                    && (Bot.HasInSpellZone(CardId.EternalSoul) || Bot.HasInSpellZone(CardId.MagicianNavigation))));
            if (partner == null)
                return false;
            AI.SelectMaterials(new[] { rods[0], partner });
            return true;
        }

        private bool ApprenticeWitchlingeff()
        {
            AI.SelectCard(CardId.MagiciansRod, CardId.DarkMagician, CardId.ApprenticeLllusionMagician);
            return true;
        }
        private bool VentriloauistsClaraAndLucikasp()
        {
            if (Bot.HasInSpellZone(CardId.LllusionMagic)) return false;
            if (Bot.HasInMonstersZone(CardId.MagiciansRod) && !Bot.HasInGraveyard(CardId.MagiciansRod) &&
                (Bot.HasInSpellZone(CardId.EternalSoul) || Bot.HasInSpellZone(CardId.MagicianNavigation)))
            {
                AI.SelectCard(CardId.MagiciansRod);
                return true;
            }
            return false;
        }
        public override void OnChainEnd()
        {
            // The base executor records resolved interruptions, excluding negated links.
            maxxc_used = enemyResolvedEffectIdList.Contains(CardId.MaxxC);
            lockbird_used = !DefaultCheckWhetherBotCanDraw();
            if (!Bot.HasInHandOrHasInMonstersZone(CardId.ApprenticeLllusionMagician)
                && Enemy.GetFaceupMonsters().Any(c => c.IsShouldNotBeTarget() && (c.Attack > 2500 || c.Defense > 2500)))
                plan_C = true;
            base.OnChainEnd();
        }

        public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
        {
            /*
            if (Enemy.HasInMonstersZone(CardId.MekkKnightMorningStar))
            {
                attackerzone = -1;
                defenderzone = -1;
                for (int a = 0; a <= 6; a++)
                    for (int b = 0; b <= 6; b++)
                    {
                        if (Bot.MonsterZone[a] != null && Enemy.MonsterZone[b] != null &&
                            SameMonsterColumn(a, b) &&
                            Bot.MonsterZone[a].IsCode(attacker.Id) && Enemy.MonsterZone[b].IsCode(defender.Id))
                        {
                            attackerzone = a;
                            defenderzone = b;
                        }
                    }
                Logger.DebugWriteLine("**********attack_zone= " + attackerzone + "  defender_zone= " + defenderzone);
                if (!SameMonsterColumn(attackerzone, defenderzone) && IsJackKnightMonster(defenderzone))
                {
                    Logger.DebugWriteLine("**********cant attack ");
                    return false;
                }
            }
            */
            //Logger.DebugWriteLine("@@@@@@@@@@@@@@@@@@@ApprenticeLllusionMagician= " + ApprenticeLllusionMagician_count);            
            if (Bot.HasInSpellZone(CardId.OddEyesWingDragon))
                big_attack = true;
            if (Duel.Player == 0 && Bot.GetMonsterCount() >= 2 && plan_C)
            {
                Logger.DebugWriteLine("*********dangerous********************* ");
                if (attacker.IsCode(CardId.OddEyesAbsoluteDragon, CardId.OddEyesWingDragon))
                    attacker.RealPower = 9999;
            }
            if (attacker.IsCode(CardId.DarkMagician, CardId.MagiciansRod, CardId.BigEye, CardId.ApprenticeWitchling,
                CardId.RedEyesDarkDragoon, CardId.PharaohsServant, CardId.DarkMagicianOfDestruction) &&
                Bot.HasInHandOrHasInMonstersZone(CardId.ApprenticeLllusionMagician))
            {
                attacker.RealPower += 2000;
            }
            if (attacker.IsCode(CardId.ApprenticeLllusionMagician) && ApprenticeLllusionMagician_count >= 2)
            {
                attacker.RealPower += 2000;
            }
            if (attacker.IsCode(CardId.CrystalWingSynchroDragon))
            {
                if (defender.Level >= 5)
                    attacker.RealPower = 9999;
                if (CrystalWingSynchroDragon_used == false)
                    return true;
            }
            if (!big_attack_used && big_attack)
            {
                attacker.RealPower = 9999;
                big_attack_used = true;
                return true;
            }
            if (attacker.IsCode(CardId.ApprenticeLllusionMagician))
                Logger.DebugWriteLine("@@@@@@@@@@@@@@@@@@@ApprenticeLllusionMagician= " + attacker.RealPower);
            return base.OnPreBattleBetween(attacker, defender);
        }
        /*
        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            for (int i = 0; i < defenders.Count; ++i)
            {
                ClientCard defender = defenders[i];
                if (Enemy.HasInMonstersZone(CardId.MekkKnightMorningStar))
                {
                    for (int b = 0; b <= 6; b++)
                    {
                        if (Enemy.MonsterZone[b] != null &&
                            SameMonsterColumn(attackerzone, b) &&
                            Bot.MonsterZone[attackerzone].IsCode(attacker.Id) && Enemy.MonsterZone[b].IsCode(defender.Id))
                        {
                            defenderzone = b;
                        }
                    }
                    if (defenderzone == -1)
                    {
                        Logger.DebugWriteLine("**********firstattackerzone= " + attackerzone + "  firstTargetzone= " + defenderzone);

                        return null;
                    }
                }
            }
            defenderzone = -1;
            return base.OnSelectAttackTarget(attacker,defenders);
        }
        */
        /*
        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {            
            for (int i = 0; i < attackers.Count; ++i)
            {                
                ClientCard attacker = attackers[i];
                for(int j = 0;j < defenders.Count;++j)
                {
                    ClientCard defender = defenders[j];
                    if (Enemy.HasInMonstersZone(CardId.MekkKnightMorningStar))
                    {
                        attackerzone = -1;
                        defenderzone = -1;
                        for(int a = 0;a <= 6;a++)
                            for(int b = 0;b <= 6;b++)
                            {
                                if (Bot.MonsterZone[a] != null && Enemy.MonsterZone[b]!=null &&
                                    SameMonsterColumn(a,b) && 
                                    Bot.MonsterZone[a].IsCode(attacker.Id) && Enemy.MonsterZone[b].IsCode(defender.Id))
                                {
                                    attackerzone = a;
                                    defenderzone = b;
                                }
                            }
                           
                        if (defenderzone != -1)                            
                            {                                
                                Logger.DebugWriteLine("**********firstattackerzone= " + attackerzone + "  firstdefenderzone= " + defenderzone);
                                return attacker;
                            }                       
                    }
                }                
            }
            return base.OnSelectAttacker(attackers,defenders);
        }
        */
        public bool MonsterRepos()
        {
            if (Bot.HasInMonstersZone(CardId.OddEyesWingDragon) || 
                Bot.HasInSpellZone(CardId.OddEyesWingDragon) || 
                Bot.HasInMonstersZone(CardId.OddEyesAbsoluteDragon))
            {
                if (Card.IsAttack())
                    return false;
            }
            if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) || (Bot.HasInHand(CardId.ApprenticeLllusionMagician)))
            {
                if (Card.IsAttack())
                    return false;
            }
            if (Card.IsFacedown())
                return true;
            return base.DefaultMonsterRepos();
        }

    }
}