using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using WindBot.Game;
using WindBot.Game.AI;

namespace WindBot.Game.AI.Decks
{
    [Deck("Shaddoll_2025", "AI_Shaddoll_2025")]
    public class Shaddoll_2025Executor : DefaultExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int ArmageddonKnight = 28985331; // Armageddon Knight
            public const int ShaddollBeast = 3717252; // Shaddoll Beast
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"
            public const int TohushaddollGrysta = 95072744; // Tohushaddoll Grysta
            public const int DracotailFaimena = 1498449; // Dracotail Faimena
            public const int ShaddollDragon = 77723643; // Shaddoll Dragon
            public const int ShaddollSquamata = 30328508; // Shaddoll Squamata
            public const int TearlamentsScheiren = 572850; // Tearlaments Scheiren
            public const int BlazingCartesia = 95515789; // Blazing Cartesia, the Virtuous
            public const int NaelshaddollAriel = 97518132; // Naelshaddoll Ariel
            public const int MulcharmyPurulia = 84192580; // Mulcharmy Purulia
            public const int MulcharmyFuwalos = 42141493; // Mulcharmy Fuwalos
            public const int ReeshaddollWendi = 51023024; // Reeshaddoll Wendi
            public const int ShaddollHedgehog = 4939890; // Shaddoll Hedgehog
            public const int DrollLockBird = 94145021; // Droll & Lock Bird
            public const int EffectVeiler = 97268402; // Effect Veiler

            // Spell Cards
            public const int VoidUnleashing = 61345801; // Void Unleashing
            public const int ElShaddollFusion = 6417578; // El Shaddoll Fusion
            public const int FusionDeployment = 6498706; // Fusion Deployment
            public const int LevShaddollFusion = 34950192; // Lev Shaddoll Fusion
            public const int ShaddollFusion = 44394295; // Shaddoll Fusion

            // Trap Cards
            public const int ReshShaddollIncarnation = 23912837; // Resh Shaddoll Incarnation
            public const int ShaddollSchism = 21011044; // Shaddoll Schism

            // Extra Deck
            public const int ElShaddollMeshachrer = 32467459; // El Shaddoll Meshachrer
            public const int ElShaddollShekhinaga = 74822425; // El Shaddoll Shekhinaga
            public const int ElShaddollAnoyatyllis = 19261966; // El Shaddoll Anoyatyllis
            public const int ElShaddollConstruct = 20366274; // El Shaddoll Construct
            public const int GranguignolDuskDragon = 24915933; // Granguignol the Dusk Dragon
            public const int ElShaddollApkallone = 50907446; // El Shaddoll Apkallone
            public const int LunalightPerfumeDancer = 81196066; // Lunalight Perfume Dancer
            public const int ReeshaddollWendikuruhu = 8852158; // Reeshaddoll Wendikuruhu
            public const int ElShaddollWinda = 94977269; // El Shaddoll Winda
            public const int InfernoidEvil = 97051536; // Infernoid Evil

            // Side Deck
            public const int ElShaddollGrysta = 48424886; // El Shaddoll Grysta
            public const int ShaddollConstruct = 86938484; // Shaddoll Construct

            // Other card references
            public const int Mathematician = 41386308; // Mathematician
        }

        private const int ShaddollSetcode = 0x9d;

        // Going first, converge on the same board from whichever links resolve.
        // Lev -> Apkallone -> discard Squamata -> send Grysta -> Meshachrer -> Void.
        // Knight -> Squamata -> Grysta -> Meshachrer -> Lev -> Infernoid Evil -> Void.
        // Void revealing a Shaddoll monster -> Lev + Schism. Mesh can now fetch El Fusion.
        // Void revealing Schism -> Lev + monster. Keep Schism, then Mesh finds El Fusion.
        // Scheiren -> observe the hand send and mill, then replan from the actual GY.
        //
        // Lev tributes Mesh for Construct. Hedgehog finds Wendi, or Construct
        // supplies a DARK for Schism if Wendi is held. Void can resolve before
        // the tribute when a safe reveal is available. Keep Wendi + Construct
        // for El Fusion -> Wendikuruhu. Recover El Fusion, flip Ariel, return
        // Squamata face-down, then set El Fusion and Schism. On their turn
        // Schism can make Winda from the GY without spending the set removal.
        // These milestones describe progress, never proof of the final board.
        private enum LevRouteStage
        {
            None,
            ApkalloneSent,
            SquamataDiscarded,
            TohushaddollSent,
            MeshachrerSummoned,
            VoidSearched,
            ConstructSummoned,
            HedgehogSent,
            WendiReady,
            ControlSpellsReady,
            WendikuruhuSummoned,
            ControlShellPrepared
        }

        [Flags]
        private enum OpponentCapability
        {
            None = 0,
            Negate = 1,
            Removal = 2,
            Recursion = 4,
            Protection = 8,
            Floodgate = 16,
            QuickInteraction = 32,
            GraveInteraction = 64,
            RepeatableEngine = 128,
            AdvantageEngine = 256
        }

        private readonly HashSet<int> _usedEffects = new HashSet<int>();
        private readonly HashSet<ClientCard> _usedMeshSearches = new HashSet<ClientCard>();
        private bool _ownDrawOnSummon;
        private int _specialSummonsThisTurn;
        private int _opponentSpecialSummonsThisTurn;
        private ChainInfo _coveredOpponentLink;
        private int _pendingFusionTargetId;
        private int _pendingFusionOwnerId;
        private CardType _voidRevealedType;
        private CardType _voidOriginalType;
        private bool _pendingReshPayment;
        private int _voidDiscardedMonsterId;
        private bool _shaddollExtraDeckLock;
        // The oath limits future summons. A separate activity counter checks
        // earlier successes, even after the summoned card leaves the field.
        private bool _incompatibleExtraSummoned;
        private readonly HashSet<ClientCard> _pendingExtraSummons = new HashSet<ClientCard>();
        private bool _levTributedMesh;
        private ClientCard _levTributedApkallone;
        private bool _levOpponentTurnBranch;
        private bool _levMeshSearchResolved;
        private bool _levStarterInterrupted;
        private bool _levDumpObserved;
        private bool _waitingForLevWendi;
        private bool _elFusionWithoutSchism;
        private ClientCard _preferredGraveTrigger;
        private LevRouteStage _levRouteStage;
        // Track a resolved starter, not merely an attempted activation.
        private bool _armageddonRouteStarted;
        private bool _armageddonMeshSummoned;
        private readonly HashSet<ClientCard> _answeredOpponentBodies = new HashSet<ClientCard>();

        private enum RouteGoal { Hold, RemoveBlocker, Knight, LevStart, MeshRecovery, ConstructControl, FinishControl, FlipEngine, RestoreEngine }
        private sealed class RoutePlan
        {
            public RouteGoal Goal;
            public string Reason;
            public readonly HashSet<int> Reserved = new HashSet<int>();
        }
        private sealed class FusionPlan
        {
            public int Target;
            public int Score;
            public List<ClientCard> Materials;
        }
        private bool _normalSpent;
        private bool _lastPlanLogged;
        private string _lastPlanKey;
        private readonly HashSet<string> _decisionMessages = new HashSet<string>();
        private readonly HashSet<ClientCard> _schismBodies = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _pendingRemoval = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _pendingNegation = new HashSet<ClientCard>();
        private readonly HashSet<int> _usedEnemyFieldEffects = new HashSet<int>();
        private readonly Dictionary<ClientCard, HashSet<int>> _fieldActivations = new Dictionary<ClientCard, HashSet<int>>();
        private readonly HashSet<ChainInfo> _formerFieldLinks = new HashSet<ChainInfo>();
        private bool _lostWinda;
        private readonly HashSet<ClientCard> _resolvedFieldEffects = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _chosenFusionMaterials = new HashSet<ClientCard>();
        private List<ClientCard> _selectedFusionGroup;
        private int _queuedTargetOwner;
        private int _grystaCopyId;
        private readonly HashSet<ClientCard> _wendikuruhuFlipped = new HashSet<ClientCard>();
        private bool _wendikuruhuFlipDownPrompt;
        private bool _dragonDestroyMode;
        private bool _levRecycledWendikuruhu;
        private readonly HashSet<ClientCard> _properlySummonedFusions = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _enemyExtraOrigin = new HashSet<ClientCard>();

        // V10: public-state tactical evaluation shared by the deck's actions.
        private enum EffectUse { Affect, Target, Destroy, Bounce, Flip, Negate, Send }
        private readonly HashSet<ClientCard> _enemySpentNegateBodies = new HashSet<ClientCard>();
        private readonly HashSet<int> _enemySpentNegateNames = new HashSet<int>();

        private int SourceLevel(int id)
        {
            NamedCard source = NamedCard.Get(id);
            return source == null ? 0 : source.Level;
        }
        private bool CanApplyEffect(ClientCard target, CardType sourceType, int sourceId, EffectUse use, bool targets)
        {
            if (target == null) return false;
            // A live Equip can protect even a negated monster.
            if (use == EffectUse.Destroy && target.EquipCards.Any(e => e.IsFaceup() && !e.IsDisabled() &&
                EffectText(e).Contains("equipped monster cannot be destroyed by card effects"))) return false;
            if (!target.IsFaceup() || target.IsDisabled()) return true;
            if (LikelyUnaffectedByActivatedEffect(target, sourceType, SourceLevel(sourceId))) return false;
            string text = EffectText(target).Replace('’', '\'');
            // Only infer self-protection from clauses about this card, not effects granting protection to other cards.
            foreach (string part in text.Split(new[] { '.', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = part.Trim();
                if (t.Contains("target 1") || t.Contains("target up to") || t.Contains("you can make") || t.Contains("your opponent controls cannot")) continue;
                if (targets && (t.StartsWith("cannot be targeted by") || t.StartsWith("this card cannot be targeted by") ||
                    t.StartsWith("neither player can target this card") || t.StartsWith("your opponent cannot target this card") || t.StartsWith("cannot be targeted or destroyed by") || t.StartsWith("this card cannot be targeted or destroyed by")))
                {
                    if (t.Contains("card effects") || t.Contains("effects") &&
                        (((sourceType & CardType.Monster) != 0 && t.Contains("monster")) ||
                         ((sourceType & CardType.Spell) != 0 && t.Contains("spell")) ||
                         ((sourceType & CardType.Trap) != 0 && t.Contains("trap")))) return false;
                }
                if (use == EffectUse.Destroy && (t.StartsWith("cannot be destroyed") || t.StartsWith("this card cannot be destroyed") || t.StartsWith("cannot be targeted or destroyed by") || t.StartsWith("this card cannot be targeted or destroyed by")) &&
                    (t.Contains("by card effects") || t.Contains("by your opponent's card effects") || t.Contains("by battle or card effects") ||
                     t.Contains("by battle or your opponent's card effects"))) return false;
            }
            return true;
        }
        private bool CanFlipEnemy(ClientCard target)
        {
            // Wendikuruhu does not target in its printed effect. Target protection is not effect immunity.
            return target != null && target.IsFaceup() && !target.HasType(CardType.Link) &&
                CanApplyEffect(target, CardType.Monster, CardId.ReeshaddollWendikuruhu, EffectUse.Flip, false);
        }
        private bool HasLiveEnemyNegate(ClientCard source, CardType sourceType, bool specialSummoned)
        {
            return Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c => EnemyNegateCanAnswer(c, source, sourceType, specialSummoned));
        }
        private bool EnemyNegateCanAnswer(ClientCard threat, ClientCard source, CardType sourceType, bool specialSummoned)
        {
            if (threat == null || !threat.IsFaceup() || threat.IsDisabled() ||
                _enemySpentNegateBodies.Contains(threat) || _enemySpentNegateNames.Contains(threat.Id)) return false;
            string text = EffectText(threat).Replace('’', '\'');
            foreach (string part in text.Split(new[] { '.', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = part.Trim();
                if (!(t.Contains("negate the activation") || t.Contains("negate that effect") || t.Contains("negate the effect"))) continue;
                if (!(t.Contains("quick effect") || t.StartsWith("when ") || t.StartsWith("if "))) continue;
                if (t.Contains("discard this card") || t.Contains("send this card from your hand")) continue;
                if ((t.Contains("special summoned monster") || t.Contains("special summoned monsters")) && !specialSummoned) continue;
                if ((t.Contains("spell/trap card or effect") || t.Contains("spell/trap card is activated")) && !t.Contains("monster effect") && (sourceType & CardType.Monster) != 0) continue;
                if ((t.Contains("monster activates its effect") || t.Contains("monster effect is activated") || t.Contains("monster effect:")) && (sourceType & CardType.Monster) == 0) continue;
                if (t.Contains("would special summon") || t.Contains("would be summoned")) continue;
                if (t.Contains("in your hand") && Enemy.Hand.Count == 0) continue;
                if (source != null && !t.Contains("negate the activation") && !CanApplyEffect(source, threat.IsMonster() ? CardType.Monster : threat.IsTrap() ? CardType.Trap : CardType.Spell, threat.Id, EffectUse.Negate, false))
                {
                    // CanApplyEffect's protection wording is relative to the target's opponent, also true here.
                    continue;
                }
                return true;
            }
            return false;
        }
        private bool HasControlPiecesToPreserve()
        {
            // Even after the Flip resolves, avoid spending both pieces on
            // a low-value Fusion while Schism can still answer the threat.
            return LiveMonster(CardId.ReeshaddollWendikuruhu) && Bot.GetMonsters().Any(c =>
                c.HasType(CardType.Flip) && IsShaddollMonster(c));
        }
        private bool ThreatenedMaterial(FusionPlan plan)
        {
            return plan != null && plan.Materials.Any(c=>c.Location==CardLocation.MonsterZone && EnemyThreatens(c));
        }
        private bool IsLiveSchism()
        {
            return Bot.GetSpells().Any(c=>c.IsCode(CardId.ShaddollSchism) && !c.IsDisabled());
        }
        private bool WindaBlocksFurtherSummon()
        {
            return _specialSummonsThisTurn >= 1 && (FunctionalWinda() || Enemy.GetMonsters().Any(LimitsSpecialSummons));
        }
        private bool IsMulcharmy(ClientCard c)
        {
            return c != null && c.IsCode(CardId.MulcharmyFuwalos, CardId.MulcharmyPurulia);
        }
        private bool HasVoidPair(CardType revealed)
        {
            if (Bot.Deck.Count <= 2) return false;
            bool monster = ShaddollMainMonsterIds.Any(Bot.HasInDeck);
            bool spell = Bot.HasInDeck(CardId.LevShaddollFusion) || Bot.HasInDeck(CardId.ElShaddollFusion) || Bot.HasInDeck(CardId.ShaddollFusion);
            bool trap = Bot.HasInDeck(CardId.ShaddollSchism) || Bot.HasInDeck(CardId.ReshShaddollIncarnation);
            return revealed == CardType.Monster ? spell && trap : revealed == CardType.Spell ? monster && trap : revealed == CardType.Trap && monster && spell;
        }
        private bool VoidCanSearchNow()
        {
            return DefaultCheckWhetherBotCanSearch() &&
                Bot.Hand.Any(c => IsShaddollCard(c) && HasVoidPair(GetBaseType(c)));
        }
        private bool VoidHasPotentialPair()
        {
            return HasVoidPair(CardType.Monster) || HasVoidPair(CardType.Spell) || HasVoidPair(CardType.Trap);
        }

        // A control engine is a repeatable interaction, not simply a large monster.
        private bool FlipEngineLive()
        {
            // Mesh revives face-up. A Flip monster in that position cannot
            // start Wendikuruhu's effect or pay for turning an enemy face-down.
            return LiveMonster(CardId.ReeshaddollWendikuruhu) && Bot.GetMonsters().Any(c =>
                c.IsFacedown() && c.HasType(CardType.Flip) && IsShaddollMonster(c));
        }
        private bool HasCopyFuel()
        {
            return Bot.Graveyard.Any(c => c.HasType(CardType.Flip) && IsShaddollMonster(c) && !c.IsCode(CardId.TohushaddollGrysta));
        }
        private bool HasGrystaBody()
        {
            return Bot.GetMonsters().Any(c => c.IsCode(CardId.TohushaddollGrysta));
        }
        private bool HasArielRecovery()
        {
            return Bot.Banished.Any(c => IsShaddollMonster(c) && (!c.HasType(CardType.Fusion) || _properlySummonedFusions.Contains(c))) && Bot.GetMonsterCount() < 5 &&
                (!FunctionalWinda() || _specialSummonsThisTurn == 0);
        }
        private bool EnemyDeckFusionWindow()
        {
            return Enemy.GetMonsters().Any(c => c.IsFaceup() && _enemyExtraOrigin.Contains(c));
        }
        private bool EnemyThreatens(ClientCard c)
        {
            return c != null && Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1 && link.Targets.Contains(c));
        }
        private bool UsefulEnemyGrave()
        {
            return Enemy.Graveyard.Any(c => GraveDisruptionScore(c) >= 300);
        }
        private int ControlEngineValue(ClientCard c)
        {
            if (c == null || c.Location != CardLocation.MonsterZone || c.Controller != 0) return 0;
            if (c.IsCode(CardId.ReeshaddollWendikuruhu)) return FlipEngineLive() ? 260 : 155;
            if (c.IsCode(CardId.TohushaddollGrysta)) return HasCopyFuel() || LiveMonster(CardId.ReeshaddollWendikuruhu) ? 225 : 115;
            if (c.IsCode(CardId.NaelshaddollAriel) && (HasArielRecovery() || (LiveMonster(CardId.ReeshaddollWendikuruhu) && Bot.Banished.Any(IsShaddollMonster)))) return 145;
            if (c.IsCode(CardId.ElShaddollWinda) && c.IsFaceup() && !c.IsDisabled()) return 180;
            if (c.IsCode(CardId.ElShaddollMeshachrer) && !_usedMeshSearches.Contains(c)) return 100;
            return 0;
        }
        private int CopyEffectValue(int id)
        {
            // Grysta copies the FLIP effect, not the sent-to-GY effect. The
            // copied monster's own OPT is not Grysta's activation limit.
            if (id == CardId.ShaddollDragon)
                return Enemy.GetMonsters().Concat(Enemy.GetSpells()).Where(c => !PendingRemoval(c) && CanApplyEffect(c,CardType.Monster,CardId.TohushaddollGrysta,EffectUse.Bounce,true))
                    .Select(c => Math.Max(0, RemovalScore(c))).DefaultIfEmpty(0).Max() >= 700 ? 240 :
                    Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c=>!PendingRemoval(c) && CanApplyEffect(c,CardType.Monster,CardId.TohushaddollGrysta,EffectUse.Bounce,true)) ? 100 : -100;
            if (id == CardId.ShaddollSquamata)
                return Enemy.GetMonsters().Any(c => !PendingRemoval(c) && CanApplyEffect(c,CardType.Monster,CardId.TohushaddollGrysta,EffectUse.Destroy,true)) ? 145 : -100;
            if (id == CardId.NaelshaddollAriel)
                return HasArielRecovery() ? (Bot.Banished.Any(c => c.IsCode(CardId.TohushaddollGrysta)) && !HasGrystaBody() ? 260 : 170) : -100;
            if (id == CardId.ReeshaddollWendi)
                return Bot.GetMonsterCount() < (FlipEngineLive() && Bot.HasInSpellZone(CardId.ShaddollSchism)?4:5) && (!FunctionalWinda() || _specialSummonsThisTurn == 0) &&
                    ShaddollMainMonsterIds.Any(x => x != CardId.ReeshaddollWendi && Bot.HasInDeck(x)) ?
                    (LiveMonster(CardId.ReeshaddollWendikuruhu) && Bot.GetMonsters().Count(c=>c.HasType(CardType.Flip)) <= 1 ? 270 :
                     !HasGrystaBody() && Bot.HasInDeck(CardId.TohushaddollGrysta) ? 250 : 155) : -100;
            if (id == CardId.ShaddollBeast)
                return Bot.Deck.Count > 2 && DefaultCheckWhetherBotCanDraw() ? (Bot.Hand.Count <= 2 ? 205 : 150) : -100;
            if (id == CardId.ShaddollHedgehog)
                return DefaultCheckWhetherBotCanSearch() && ShaddollSpellTrapIds.Any(Bot.HasInDeck) ?
                    (!Bot.HasInHandOrInSpellZone(CardId.ShaddollSchism) ? 210 : 140) : -100;
            return -100;
        }
        private bool CopyAnswersBlocker(int id)
        {
            if(id==CardId.ShaddollDragon) return CanRemoveCriticalWith(CardId.TohushaddollGrysta,EffectUse.Bounce,true);
            if(id==CardId.ShaddollSquamata) return Enemy.GetMonsters().Any(c=>CriticalBlocker(c) &&
                !PendingRemoval(c) && CanApplyEffect(c,CardType.Monster,CardId.TohushaddollGrysta,EffectUse.Destroy,true));
            return false;
        }
        private int BestCopyEffectValue()
        {
            return Bot.Graveyard.Where(c => IsShaddollMonster(c) && c.HasType(CardType.Flip) && !c.IsCode(CardId.TohushaddollGrysta))
                .Select(c => CopyEffectValue(c.Id)).DefaultIfEmpty(-100).Max();
        }
        private int FlipDownControlScore(ClientCard c)
        {
            if (c == null || !c.IsFaceup() || c.HasType(CardType.Link) || c.HasType(CardType.Token)) return -10000;
            if (c.Controller == 0 && c.IsCode(CardId.ReeshaddollWendikuruhu, CardId.ElShaddollWinda)) return -10000;
            if (c.Controller == 1)
            {
                if (!CanFlipEnemy(c)) return -10000;
                if (IsWorthWendikuruhuInterruption(c)) return 200 + OpponentThreatScore(c) / 4;
                // On our turn a large attacker can be easier to clear in defense.
                if (Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && c.IsAttack() &&
                    c.Attack > c.Defense && !CanClearByOrdinaryBattle(c) && !c.HasType(CardType.Flip) &&
                    !_fieldActivations.ContainsKey(c) && !c.IsDisabled())
                    return 200;
                return -10000;
            }
            if (!IsShaddollMonster(c) || !c.HasType(CardType.Flip) || c.HasType(CardType.Fusion)) return -10000;
            if (c.IsCode(CardId.TohushaddollGrysta) && HasCopyFuel()) return 360;
            if (c.IsCode(CardId.NaelshaddollAriel) && HasArielRecovery()) return 240;
            return 100 + (EffectUsed(c.Id) ? 45 : 0) + Math.Max(0, CopyEffectValue(c.Id)) / 4;
        }
        private int FlipUpControlScore(ClientCard c)
        {
            if (c == null || c.Controller != 0 || !c.IsFacedown() || !c.HasType(CardType.Flip)) return -10000;
            int ownEffect = FlipUpScore(c);
            if (Duel.Player == 1 && ownEffect <= 0 && c.IsCode(CardId.ShaddollSquamata, CardId.ShaddollDragon) &&
                !EnemyThreatens(c) && !Enemy.GetMonsters().Any(IsWorthWendikuruhuInterruption) &&
                !Bot.GetMonsters().Any(x => x.IsCode(CardId.ReeshaddollWendikuruhu) && EnemyThreatens(x)))
                return -100;
            // Even a spent Flip monster can fund a meaningful position change.
            // Do not confuse its OPT with Wendikuruhu's separate OPT.
            bool usefulReset = Bot.GetMonsters().Any(x=>x.IsFaceup() && FlipDownControlScore(x)>0);
            bool usefulDisruption = Enemy.GetMonsters().Any(IsWorthWendikuruhuInterruption);
            return Math.Max(ownEffect, usefulDisruption || usefulReset ? 65 : -100);
        }
        private IList<ClientCard> SelectUsefulFlips(IList<ClientCard> cards, int min, int max, Func<ClientCard,int> score)
        {
            List<ClientCard> good = cards.Where(c => score(c) > 0).OrderByDescending(score).ToList();
            // Each main-deck Shaddoll shares its Flip use across copies.
            // FillSelection still honors a mandatory minimum if names run out.
            var names = new HashSet<int>();
            good = good.Where(c => !ShaddollMainMonsterIds.Contains(c.Id) ||
                (!_wendikuruhuFlipped.Any(old => old.IsCode(c.Id)) && names.Add(c.Id))).ToList();
            int desired = good.Count;
            if (Duel.Player == 0 && IsLevRouteActive() && HasArielRecovery() &&
                good.Any(c => c.IsCode(CardId.NaelshaddollAriel)) && Enemy.GetFieldCount() == 0)
            {
                good = good.OrderByDescending(c => c.IsCode(CardId.NaelshaddollAriel)).ToList();
                desired = 1;
            }
            // Avoid exposing all future flip fuel when there is no meaningful
            // reset target. The engine can request repeated one-card selections.
            if (good.Count > 1 && good.All(c=>c.IsFacedown() && c.Controller==0) &&
                !Bot.GetMonsters().Any(c=>c.IsFaceup() && FlipDownControlScore(c)>0) &&
                !Enemy.GetMonsters().Any(IsWorthWendikuruhuInterruption)) desired = 1;
            int count = Math.Min(max, Math.Max(min, desired));
            if (count <= 0) return new List<ClientCard>();
            IList<ClientCard> result = FillSelection(good, cards, count, count);
            TraceDecision("FLIP", string.Join(",", result.Select(c => c.Id)));
            return result;
        }


        // Bounded GOAP over the public Shaddoll combo state. Each action has
        // preconditions and explicit resource transitions. No additive utility
        // scores are used to choose a path. Engine offers remain authoritative.
        // Both beams run synchronously. A menu can visit many activation predicates
        // and score the same position again while evaluating a fallback. All such
        // searches share one deadline, including the wait for process capacity.
        private static readonly SemaphoreSlim SearchSlots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _plannerLifetime = new CancellationTokenSource();
        private PlanningBudget _decisionBudget;

        private sealed class PlanningBudget
        {
            private readonly CancellationToken _token;
            private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
            private int _remainingNodes = 16000;
            private bool _slotTimedOut;

            public PlanningBudget(CancellationToken token)
            {
                _token = token;
            }

            // Reserve the tail of the same absolute deadline for scoring.
            public bool StopExpanding
            {
                get { return Expired || _remainingNodes <= 16 || _clock.ElapsedMilliseconds >= 375; }
            }

            public bool Expired
            {
                get { return _slotTimedOut || _token.IsCancellationRequested || _clock.ElapsedMilliseconds >= 450 || _remainingNodes <= 0; }
            }

            public bool Visit()
            {
                if (StopExpanding) return false;
                _remainingNodes--;
                return true;
            }

            public T Run<T>(Func<T> search) where T : class
            {
                if (Expired) return null;
                bool entered = false;
                try
                {
                    entered = SearchSlots.Wait(Math.Max(0, 450 - (int)_clock.ElapsedMilliseconds), _token);
                    // The semaphore can time out just before the stopwatch reaches
                    // the deadline. Close this decision even if a slot opens meanwhile.
                    if (!entered)
                    {
                        _slotTimedOut = true;
                        return null;
                    }
                    if (Expired) return null;
                    T result = search();
                    return _token.IsCancellationRequested ? null : result;
                }
                catch (OperationCanceledException)
                {
                    return null;
                }
                finally
                {
                    if (entered) SearchSlots.Release();
                }
            }
        }

        private PlanningBudget DecisionBudget()
        {
            return _decisionBudget ?? (_decisionBudget = new PlanningBudget(_plannerLifetime.Token));
        }

        private void OnPlannerDisconnected(Exception error)
        {
            // Search has no worker to join. Cancel any gate waiter and prevent
            // any subsequent callback from reusing a predicted choice.
            _plannerLifetime.Cancel();
            ClearOpeningCommit();
            _nextOpening = null;
            _goapVoidStep = null;
            _pendingConversion = null;
            _goapConstructCommitted = _goapWendikuruhuCommitted = _goapLevDumpEvil = false;
            _planningMenu = null;
        }

        private enum ControlAction
        {
            MeshSearch, ActivateLev, VoidSearch, TributeMesh, ConstructHedgehog, ConstructResh,
            FuseWendikuruhu, FuseWithMesh, FlipHedgehog, TributeWind, FuseShekhinaga
        }

        private ControlAction? _pendingConversion;
        private sealed class ControlStep
        {
            public ControlAction Action;
            public int A, B, C, D;
            public override string ToString() { return Action + "(" + A + "," + B + "," + C + "," + D + ")"; }
        }
        private sealed class ControlState
        {
            public Dictionary<int,int> Hand = new Dictionary<int,int>();
            public Dictionary<int,int> Deck = new Dictionary<int,int>();
            public bool IncompatibleExtra, Mesh, Construct, Lev, MeshSearch, LevStart, VoidSearch, Tribute, Hedgehog, ConstructSend, ReshInGrave, ReshSet, SchismSet, Done, HandTrapSpent;
            public int Life;
            public bool PaidSearch, SecondMesh, Wind, WindInGrave, WendiUp, WendiSet, HedgehogSet, HedgehogUp, Shekhinaga;
            public List<ControlStep> Path = new List<ControlStep>();
            public int Count(int id) { int n; return Hand.TryGetValue(id, out n) ? n : 0; }
            public bool Has(int id) { return Count(id) > 0; }
            public bool HasDeck(int id) { return Deck.ContainsKey(id); }
            public bool TakeDeck(int id) { int n; if(!Deck.TryGetValue(id,out n)) return false; if(n>1) Deck[id]=n-1; else Deck.Remove(id); return true; }
            public void Add(int id) { Hand[id] = Count(id) + 1; }
            public void Spend(int id) { if (Count(id) > 1) Hand[id]--; else Hand.Remove(id); }
            public ControlState MemberwiseCloneForDiscard()
            {
                var n=(ControlState)MemberwiseClone();
                n.Hand=new Dictionary<int,int>(Hand); n.Deck=new Dictionary<int,int>(Deck);
                n.Path=new List<ControlStep>(Path); return n;
            }
            public ControlState Next(ControlAction action, int a=0, int b=0, int c=0, int d=0)
            {
                var n = (ControlState)MemberwiseClone();
                n.Hand = new Dictionary<int,int>(Hand);
                n.Deck = new Dictionary<int,int>(Deck);
                n.Path = new List<ControlStep>(Path) { new ControlStep { Action=action, A=a, B=b, C=c, D=d } };
                return n;
            }
            public string Key()
            {
                return string.Join(",",Hand.OrderBy(x=>x.Key).Select(x=>x.Key+":"+x.Value)) + "|" +
                    string.Join(",",Deck.OrderBy(x=>x.Key).Select(x=>x.Key+":"+x.Value)) + "|" +
                    Life + "|" + string.Join("", new[] { IncompatibleExtra, Mesh, Construct, Lev, MeshSearch, LevStart, VoidSearch,
                        Tribute, Hedgehog, ConstructSend, ReshInGrave, ReshSet, SchismSet, Done, HandTrapSpent,
                        PaidSearch, SecondMesh, Wind, WindInGrave, WendiUp, WendiSet, HedgehogSet, HedgehogUp,
                        Shekhinaga }.Select(x => x ? "1" : "0"));
            }
            public bool HasSchism { get { return SchismSet || Has(CardId.ShaddollSchism); } }
            public bool HasResh { get { return ReshInGrave || ReshSet || Has(CardId.ReshShaddollIncarnation); } }
        }
        private ControlStep _goapVoidStep;
        private bool _goapLevDumpEvil;
        private readonly Dictionary<string,List<ControlStep>> _goapCache = new Dictionary<string,List<ControlStep>>();
        private bool _goapConstructCommitted;
        private bool _goapWendikuruhuCommitted;

        private static readonly int[] ControlSearchIds = {
            CardId.ReeshaddollWendi, CardId.ElShaddollFusion, CardId.ShaddollSchism,
            CardId.ReshShaddollIncarnation, CardId.VoidUnleashing, CardId.LevShaddollFusion,
            CardId.ShaddollHedgehog, CardId.ShaddollFusion, CardId.ShaddollSquamata,
            CardId.ShaddollDragon, CardId.ShaddollBeast, CardId.NaelshaddollAriel, CardId.TohushaddollGrysta
        };
        private static int ControlType(int id)
        {
            if (ShaddollMainMonsterIds.Contains(id)) return 1;
            if (id == CardId.ShaddollSchism || id == CardId.ReshShaddollIncarnation) return 4;
            if (ShaddollSpellTrapIds.Contains(id)) return 2;
            return 0;
        }
        [Flags]
        private enum EngineBlock { None=0, GraveDestination=1, GraveEffects=2, Search=4, Summon=8, MonsterEffects=16, FusionResponse=32 }

        private EngineBlock ReadEngineBlock(ClientCard c)
        {
            if(c==null || !c.IsFaceup() || c.IsDisabled() ||
                !(c.IsMonster() || c.HasType(CardType.Continuous | CardType.Field | CardType.Equip | CardType.Pendulum)))
                return EngineBlock.None;
            string t=EffectText(c).Replace('’','\'');
            EngineBlock b=EngineBlock.None;
            foreach(string raw in t.Split(new[]{'.','\n','\r'},StringSplitOptions.RemoveEmptyEntries))
            {
                string p=raw.Trim();
                if (p.Contains("while this card is equipped") &&
                    !c.EquipCards.Any(e => e.IsFaceup() && MatchesQuotedName(p, e))) continue;
                if (HandCost(p) || GraveCost(p)) continue;
                if(p.Contains("instead") && p.Contains("banish") &&
                    (p.Contains("sent to the gy") || p.Contains("sent to your opponent's gy") ||
                     p.Contains("sent to the graveyard") || p.Contains("sent to your opponent's graveyard")) &&
                    (p.Contains("any card") || p.Contains("any monster") || p.Contains("cards") || p.Contains("monsters")) &&
                    !p.Contains("you can") && !p.Contains("target") &&
                    !p.Contains("sent to your gy") && !p.Contains("sent to your graveyard"))
                    b|=EngineBlock.GraveDestination;
                if((p.Contains("neither player") || p.Contains("your opponent")) &&
                   (p.Contains("cannot activate") || p.Contains("can't activate")) &&
                   (p.Contains("in the gy") || p.Contains("in their gy") || p.Contains("in their graveyard") || p.Contains("in the graveyard")))
                    b|=EngineBlock.GraveEffects;
                if((p.Contains("neither player") || p.Contains("your opponent")) &&
                   p.Contains("cannot add") && p.Contains("deck") && p.Contains("hand"))
                    b|=EngineBlock.Search;
                if((p.Contains("neither player can special summon") || p.Contains("your opponent cannot special summon") ||
                    p.Contains("your opponent can only special summon")) && !p.Contains("except"))
                    b|=EngineBlock.Summon;
                if((p.Contains("negate the effects of all") || p.Contains("effects of all") && p.Contains("are negated")) &&
                    p.Contains("monster")) b|=EngineBlock.MonsterEffects;
                if(p.Contains("cannot activate") && p.Contains("fusion") &&
                    (p.Contains("in response") || p.Contains("when") || p.Contains("activated")) &&
                    (p.Contains("your opponent") || p.Contains("neither player")))
                    b|=EngineBlock.FusionResponse;
            }
            return b;
        }
        private EngineBlock CurrentEngineBlocks()
        {
            EngineBlock result = EngineBlock.None;
            if (!DefaultCheckWhetherBotCanSearch())
                result |= EngineBlock.Search;
            if (DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck))
                result |= EngineBlock.GraveDestination;
            foreach(var c in Enemy.GetMonsters().Concat(Enemy.GetSpells())) result|=ReadEngineBlock(c);
            foreach(var c in Bot.GetMonsters().Concat(Bot.GetSpells()))
            {
                // Ignore one-sided replacement effects on our own field.
                if ((ReadEngineBlock(c) & EngineBlock.GraveDestination) != 0 &&
                    !EffectText(c).Contains("your opponent's gy")) result |= EngineBlock.GraveDestination;
            }
            if (enemyResolvedEffectIdList.Any(id => Clauses(PublicText(id)).Any(t =>
                t.Contains("until the end") && t.Contains("sent to the gy") && t.Contains("banished instead"))))
                result |= EngineBlock.GraveDestination;
            return result;
        }
        private bool GraveEngineBlocked()
        {
            return (CurrentEngineBlocks() & (EngineBlock.GraveDestination|EngineBlock.GraveEffects))!=0;
        }
        private bool GraveDestinationBlocked()
        {
            return (CurrentEngineBlocks() & EngineBlock.GraveDestination)!=0;
        }
        private bool CriticalBlocker(ClientCard c)
        {
            return c!=null && c.Controller==1 && ReadEngineBlock(c)!=EngineBlock.None;
        }
        private bool HasCriticalBlocker()
        {
            return Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(CriticalBlocker);
        }
        private bool CanRemoveCriticalWith(int source,EffectUse use,bool target)
        {
            return Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c=>CriticalBlocker(c) &&
                !PendingRemoval(c) && !PendingNegation(c) && CanApplyEffect(c,CardType.Monster,source,use,target) &&
                (use!=EffectUse.Destroy || source!=CardId.ShaddollSquamata || c.IsMonster()));
        }
        private bool FusionAnswersBlocker(int owner,int id,IList<ClientCard> group)
        {
            var blockers=Enemy.GetMonsters().Concat(Enemy.GetSpells()).Where(CriticalBlocker).ToList();
            if(blockers.Count==0) return false;
            if(id==CardId.ElShaddollApkallone && !EffectUsed(CardId.ElShaddollApkallone+1) &&
                blockers.Any(c=>!PendingNegation(c) && CanApplyEffect(c,CardType.Monster,id,EffectUse.Negate,true))) return true;
            if(owner==CardId.ShaddollSchism)
            {
                var f=NamedCard.Get(id);
                if(f!=null && !GraveDestinationBlocked() &&
                    blockers.Any(c=>c.IsMonster() && CanCreditSchismRemoval(c) && (c.Attribute&f.Attribute)!=0)) return true;
            }
            if(id==CardId.ElShaddollConstruct && Duel.Player==0 && Duel.Phase==DuelPhase.Main1 &&
                blockers.Any(c=>c.IsMonster() && c.IsSpecialSummoned &&
                    CanApplyEffect(c,CardType.Monster,id,EffectUse.Destroy,false))) return true;
            if(id==CardId.ReeshaddollWendikuruhu && !EffectUsed(id) &&
                blockers.Any(c=>c.IsMonster() && CanFlipEnemy(c)) &&
                Bot.GetMonsters().Any(c=>c.IsFacedown() && c.HasType(CardType.Flip) && !group.Contains(c))) return true;
            return false;
        }
        private bool SetMonster(int id)
        {
            return Bot.GetMonsters().Any(card => card.IsCode(id) && card.IsFacedown());
        }

        private bool HasIncarnationInGrave()
        {
            return Bot.Graveyard.Any(c => c.IsCode(CardId.ReshShaddollIncarnation));
        }

        private bool SettingUpHedgehog()
        {
            return ReadyForSecondMesh() && LiveMonster(CardId.ReeshaddollWendikuruhu) &&
                !EffectUsed(CardId.LevShaddollFusion + 1) && Bot.HasInExtra(CardId.ElShaddollMeshachrer) &&
                HasIncarnationInGrave() && RecoverableElFusion() && DefaultCheckWhetherBotCanSearch() &&
                Bot.LifePoints > 2 * MeshSearchCost;
        }

        private bool ReadyForSecondMesh()
        {
            if (_incompatibleExtraSummoned) return false;
            // The longer conversion crosses the fifth summon and needs a second
            // payment. Prefer the shorter shell into public pressure or draw tax.
            return Duel.Player == 0 && IsMainPhase() && LiveLev() && Enemy.GetFieldCount() == 0 &&
                Bot.HasInExtra(CardId.ElShaddollShekhinaga) && Bot.HasInExtra(CardId.ElShaddollWinda) &&
                Bot.HasInDeck(CardId.ShaddollDragon) && Bot.Deck.Count > 5 &&
                !EffectUsed(CardId.ReshShaddollIncarnation) &&
                !enemyResolvedEffectIdList.Any(id => DrawsOnSummon(PublicText(id), CardLocation.Deck | CardLocation.Extra)) &&
                !resolvedEffectIdList.Contains(_CardId.ArtifactLancea);
        }

        private bool RecoverWind()
        {
            return Bot.Graveyard.Any(card => card.IsCode(CardId.ReeshaddollWendikuruhu) &&
                _properlySummonedFusions.Contains(card));
        }

        private bool ControlRouteWindow()
        {
            return Duel.Player == 0 && IsMainPhase() && !FunctionalWinda() &&
                (CurrentEngineBlocks() & (EngineBlock.GraveDestination|EngineBlock.GraveEffects|EngineBlock.Search|EngineBlock.Summon|EngineBlock.MonsterEffects))==0 &&
                !WindaBlocksFurtherSummon() && !ShouldStopSpecialSummoning(CardLocation.Extra) &&
                ((!LiveMonster(CardId.ReeshaddollWendikuruhu) && !EffectUsed(CardId.ReeshaddollWendi) &&
                  Bot.HasInExtra(CardId.ReeshaddollWendikuruhu) &&
                  ShaddollMainMonsterIds.Any(id => id != CardId.ReeshaddollWendi && Bot.HasInDeck(id))) ||
                 (ReadyForSecondMesh() && (LiveMonster(CardId.ReeshaddollWendikuruhu) || RecoverWind()))) &&
                Bot.GetMonsterCount() < 5;
        }
        private ControlState ReadControlState()
        {
            var x = new ControlState {
                Life = Bot.LifePoints,
                IncompatibleExtra = _incompatibleExtraSummoned,
                SecondMesh = ReadyForSecondMesh() && !EffectUsed(CardId.ShaddollFusion) && Bot.GetMonsterCount() <= 3 &&
                    Bot.HasInExtra(CardId.ElShaddollMeshachrer) && !EffectUsed(CardId.LevShaddollFusion + 1),
                Wind = LiveMonster(CardId.ReeshaddollWendikuruhu),
                WindInGrave = RecoverWind(),
                WendiUp = LiveMonster(CardId.ReeshaddollWendi),
                WendiSet = SetMonster(CardId.ReeshaddollWendi),
                HedgehogUp = LiveMonster(CardId.ShaddollHedgehog),
                HedgehogSet = SetMonster(CardId.ShaddollHedgehog),
                Mesh=LiveMonster(CardId.ElShaddollMeshachrer), Construct=LiveMonster(CardId.ElShaddollConstruct),
                Lev=LiveLev(), MeshSearch=HasLiveMeshSearch(), LevStart=!_incompatibleExtraSummoned && !EffectUsed(CardId.LevShaddollFusion),
                VoidSearch=!EffectUsed(CardId.VoidUnleashing), Tribute=!_incompatibleExtraSummoned && !EffectUsed(CardId.LevShaddollFusion+1),
                Hedgehog=!EffectUsed(CardId.ShaddollHedgehog),
                ConstructSend=Duel.SolvingChainIndex>0 && PromptIs(CardId.ElShaddollConstruct),
                SchismSet=Bot.HasInSpellZone(CardId.ShaddollSchism),
                ReshSet=Bot.HasInSpellZone(CardId.ReshShaddollIncarnation),
                ReshInGrave=Bot.Graveyard.Any(c=>c.IsCode(CardId.ReshShaddollIncarnation))
            };
            foreach (ClientCard c in Bot.Hand) x.Add(c.Id);
            foreach (int id in ControlSearchIds) { int n=Bot.GetCardCountInDeck(id); if(n>0) x.Deck[id]=n; }
            return x;
        }
        private static bool ControlHandTrap(int id)
        {
            return id==CardId.EffectVeiler || id==CardId.AshBlossomJoyousSpring ||
                id==CardId.MaxxC || id==CardId.DrollLockBird ||
                id==CardId.MulcharmyFuwalos || id==CardId.MulcharmyPurulia;
        }
        private static IEnumerable<int> ControlVoidCandidates(ControlState x,int type)
        {
            var available=ControlSearchIds.Where(id=>x.HasDeck(id) && ControlType(id)==type).ToList();
            var missing=available.Where(id=>
                (id==CardId.ReeshaddollWendi && !x.Has(id)) ||
                (id==CardId.ElShaddollFusion && !x.Has(id)) ||
                (id==CardId.LevShaddollFusion && !x.Lev && !x.Has(id) && x.LevStart) ||
                (id==CardId.ShaddollSchism && !x.HasSchism) ||
                (id==CardId.ReshShaddollIncarnation && !x.ReshInGrave && !x.ReshSet)).ToList();
            foreach(int id in missing) yield return id;
            // One interchangeable filler per type is sufficient for the
            // modeled objective; avoid enumerating every irrelevant name.
            int filler=available.Where(id=>!missing.Contains(id)).OrderBy(id=>id==CardId.ShaddollHedgehog?0:
                id==CardId.ShaddollFusion?1:2).FirstOrDefault();
            if(filler!=0) yield return filler;
        }
        private static IEnumerable<ControlState> ControlSuccessors(ControlState x, bool constructAvailable, bool evilAvailable, PlanningBudget budget)
        {
            if (x.Done) yield break;
            // Each of these branches models the guaranteed resources of a
            // successful pair of triggers. Real interruptions re-enter from the
            // observed zones and can still use the Construct branch instead.
            if (!x.IncompatibleExtra && x.SecondMesh && x.Lev && x.Tribute && x.ReshInGrave && x.Life > 2 * MeshSearchCost)
            {
                if (x.Mesh && x.Hedgehog && x.HasDeck(CardId.ShaddollHedgehog) &&
                    x.Has(CardId.ReeshaddollWendi) && x.Has(CardId.ElShaddollFusion))
                {
                    var n = x.Next(ControlAction.FuseWithMesh);
                    n.Spend(CardId.ReeshaddollWendi);
                    n.Spend(CardId.ElShaddollFusion);
                    n.TakeDeck(CardId.ShaddollHedgehog);
                    n.Mesh = n.MeshSearch = false;
                    n.Wind = n.WendiUp = n.HedgehogSet = true;
                    yield return n;
                }
                if (x.Wind && x.WendiUp && x.HedgehogSet && x.Hedgehog && x.HasDeck(CardId.ShaddollFusion))
                {
                    var n = x.Next(ControlAction.FlipHedgehog);
                    n.WendiUp = n.HedgehogSet = n.Hedgehog = false;
                    n.HedgehogUp = n.WendiSet = true;
                    n.TakeDeck(CardId.ShaddollFusion);
                    n.Add(CardId.ShaddollFusion);
                    yield return n;
                }
                if (x.Wind && x.WendiSet && x.HedgehogUp && x.Has(CardId.ShaddollFusion))
                {
                    var n = x.Next(ControlAction.TributeWind);
                    n.Wind = n.Tribute = n.SecondMesh = false;
                    n.WindInGrave = n.Mesh = n.MeshSearch = true;
                    n.Add(CardId.ElShaddollFusion);
                    yield return n;
                }
            }
            if (x.Mesh && x.WindInGrave && x.HedgehogUp && x.WendiSet && x.ReshInGrave &&
                x.Has(CardId.ShaddollFusion) && x.HasSchism && x.Has(CardId.ElShaddollFusion))
            {
                var n = x.Next(ControlAction.FuseShekhinaga);
                n.Spend(CardId.ShaddollFusion);
                n.Mesh = n.MeshSearch = n.WindInGrave = n.HedgehogUp = false;
                n.Wind = n.Shekhinaga = n.Done = true;
                yield return n;
            }
            // Construct resolves before the next idle action. Never plan a
            // Void search or El Fusion between its summon and its send.
            if (x.Construct && x.ConstructSend)
            {
                bool hasSend = false;
                if (x.Hedgehog && !x.Has(CardId.ReeshaddollWendi) &&
                    x.HasDeck(CardId.ShaddollHedgehog) && x.HasDeck(CardId.ReeshaddollWendi))
                {
                    hasSend = true;
                    var n=x.Next(ControlAction.ConstructHedgehog);
                    n.ConstructSend=false; n.Hedgehog=false; n.TakeDeck(CardId.ShaddollHedgehog);
                    n.TakeDeck(CardId.ReeshaddollWendi); n.Add(CardId.ReeshaddollWendi); yield return n;
                }
                if (!x.HasResh && x.HasDeck(CardId.ReshShaddollIncarnation))
                {
                    hasSend = true;
                    var n=x.Next(ControlAction.ConstructResh);
                    n.ConstructSend=false; n.TakeDeck(CardId.ReshShaddollIncarnation); n.ReshInGrave=true; yield return n;
                }
                if (hasSend) yield break;
            }
            if (x.Mesh && x.MeshSearch)
            {
                foreach (int id in ControlSearchIds.Where(x.HasDeck).OrderByDescending(i =>
                    x.SecondMesh && i == CardId.ElShaddollFusion && x.Has(CardId.VoidUnleashing)))
                {
                    if ((id==CardId.VoidUnleashing && !x.VoidSearch) || (id==CardId.LevShaddollFusion && !x.LevStart) ||
                        x.Has(id) || (id==CardId.ShaddollSchism && x.HasSchism) ||
                        (id==CardId.ReshShaddollIncarnation && x.HasResh) ||
                        (id==CardId.LevShaddollFusion && x.Lev)) continue;
                    var n=x.Next(ControlAction.MeshSearch,id); n.MeshSearch=false;
                    if (!x.PaidSearch) n.Life -= MeshSearchCost;
                    n.PaidSearch = false;
                    n.TakeDeck(id); n.Add(id); yield return n;
                }
            }
            if (!x.IncompatibleExtra && !x.Lev && x.LevStart && x.Has(CardId.LevShaddollFusion))
            {
                // Lev's activation can send Evil to access Void. If Void is
                // already held, Lev does not need another copy for this plan.
                if (x.Has(CardId.VoidUnleashing) || (evilAvailable && x.HasDeck(CardId.VoidUnleashing)) ||
                    x.Has(CardId.ElShaddollFusion))
                {
                    var n=x.Next(ControlAction.ActivateLev);
                    n.Lev=true; n.LevStart=false; n.Spend(CardId.LevShaddollFusion);
                    if (!n.Has(CardId.VoidUnleashing) && evilAvailable && n.TakeDeck(CardId.VoidUnleashing))
                        n.Add(CardId.VoidUnleashing);
                    yield return n;
                }
            }
            if (x.VoidSearch && x.Has(CardId.VoidUnleashing))
            {
                foreach (int reveal in ControlSearchIds.Where(id=>x.Has(id) && ControlType(id)!=0)
                    .OrderBy(id=>id==CardId.ShaddollHedgehog?0:1).GroupBy(ControlType).Select(g=>g.First()))
                {
                    int t=ControlType(reveal);
                    int[] types=new[]{1,2,4}.Where(k=>k!=t).ToArray();
                    foreach (int first in ControlVoidCandidates(x,types[0]))
                    foreach (int second in ControlVoidCandidates(x,types[1]))
                    {
                        if (budget.StopExpanding) yield break;
                        // Keep the search pair separate from the discard. A
                        // newly searched Incarnation is a legitimate GY resource.
                        var after=x.Next(ControlAction.VoidSearch,reveal,first,second);
                        // An existing monster reveal can take El Fusion and
                        // Schism together. Bank the second search in that case.
                        if (t == 1 && x.HasDeck(CardId.ShaddollSchism) && x.HasDeck(CardId.ElShaddollFusion))
                            after.SecondMesh = false;
                        after.VoidSearch=false; after.Spend(CardId.VoidUnleashing);
                        after.TakeDeck(first); after.TakeDeck(second); after.Add(first); after.Add(second);
                        var choices=after.Hand.Keys.Where(id=>id!=0 &&
                            (id!=CardId.ReeshaddollWendi || after.Count(id)>1) &&
                            (id!=CardId.ElShaddollFusion || after.Count(id)>1) &&
                            (id!=CardId.ShaddollSchism || after.Count(id)>1 || after.SchismSet) &&
                            (id!=CardId.LevShaddollFusion || after.Lev || after.Count(id)>1))
                            .OrderBy(id=>id==CardId.NaelshaddollAriel && after.Count(id)==1 ? 6 :
                                id==CardId.ReshShaddollIncarnation?0:after.Count(id)>1?1:
                                id==CardId.ShaddollHedgehog?2:ControlType(id)!=0?3:ControlHandTrap(id)?5:4)
                            .ThenBy(id=>id).ToList();
                        // Retain each distinct modeled discard effect plus one
                        // ordinary discard; do not explore equivalent hand losses.
                        var useful=choices.Where(id=>id==CardId.ReshShaddollIncarnation || id==CardId.ShaddollHedgehog)
                            .Concat(choices.Where(id=>id!=CardId.ReshShaddollIncarnation && id!=CardId.ShaddollHedgehog).Take(1));
                        foreach (int discard in useful)
                        {
                            var n=after.MemberwiseCloneForDiscard();
                            n.Path[n.Path.Count-1]=new ControlStep{Action=ControlAction.VoidSearch,A=reveal,B=first,C=second,D=discard};
                            n.Spend(discard);
                            if(ControlHandTrap(discard)) n.HandTrapSpent=true;
                            if (discard==CardId.ReshShaddollIncarnation) n.ReshInGrave=true;
                            // Model the guaranteed reachable Hedgehog search,
                            // not an unknown draw or an opponent's response.
                            if (discard==CardId.ShaddollHedgehog && n.Hedgehog && !n.Has(CardId.ReeshaddollWendi) &&
                                n.TakeDeck(CardId.ReeshaddollWendi))
                            { n.Hedgehog=false; n.Add(CardId.ReeshaddollWendi); }
                            yield return n;
                        }
                    }
                }
            }
            if (!x.IncompatibleExtra && x.Mesh && x.Lev && x.Tribute && constructAvailable)
            {
                var n=x.Next(ControlAction.TributeMesh);
                n.Mesh=false; n.MeshSearch=false; n.Construct=true; n.ConstructSend=true; n.Tribute=false; yield return n;
            }
            if (x.Construct && x.Has(CardId.ReeshaddollWendi) && x.Has(CardId.ElShaddollFusion))
            {
                var n=x.Next(ControlAction.FuseWendikuruhu);
                n.Spend(CardId.ReeshaddollWendi); n.Spend(CardId.ElShaddollFusion);
                n.Construct=false; n.Done=true; yield return n;
            }
        }
        private List<ControlStep> FindControlPlan(bool meshPrompt = false, IList<ClientCard> offered = null,
            MainPhase menu = null)
        {
            var budget = DecisionBudget();
            if (_plannerLifetime.IsCancellationRequested || !Bot.DeckTrackingActive || !ControlRouteWindow()) return null;
            var root=ReadControlState();
            if (!root.Mesh && !root.Construct && !root.Wind) return null;
            bool constructAvailable=Bot.HasInExtra(CardId.ElShaddollConstruct);
            bool evilAvailable=Bot.HasInExtra(CardId.InfernoidEvil);
            // The 800 LP are gone at a resolving search prompt. Never charge twice.
            if (meshPrompt) root.PaidSearch = root.MeshSearch = true;
            var offers=offered==null?null:new HashSet<int>(offered.Select(c=>c.Id));
            var available = menu == null ? null : new HashSet<ControlAction>(
                new[] { ControlAction.MeshSearch, ControlAction.ActivateLev, ControlAction.VoidSearch,
                    ControlAction.TributeMesh, ControlAction.FuseWendikuruhu, ControlAction.FuseWithMesh,
                    ControlAction.FlipHedgehog, ControlAction.TributeWind, ControlAction.FuseShekhinaga }
                    .Where(a => HasControlOffer(menu, a)));
            string cacheKey=root.Key()+"|"+ReadPublicOpponent().Key()+"|"+constructAvailable+"|"+evilAvailable+"|"+meshPrompt+"|"+
                (offers==null?"":string.Join(",",offers.OrderBy(x=>x))) + "|" +
                (available == null ? "*" : string.Join(",", available.OrderBy(a => a)));
            List<ControlStep> cached;
            if(_goapCache.TryGetValue(cacheKey,out cached)) return cached;
            if(_goapCache.Count>=64) _goapCache.Clear();
            var result = budget.Run(() => SearchControl(root, constructAvailable, evilAvailable, meshPrompt, offers, available, budget));
            if (!budget.StopExpanding) _goapCache[cacheKey] = result;
            return result;
        }

        private static List<ControlStep> SearchControl(ControlState root, bool constructAvailable, bool evilAvailable,
            bool meshPrompt, HashSet<int> offers, HashSet<ControlAction> available, PlanningBudget budget)
        {
            // A finite Lev route consumes an action flag on every transition.
            // Keep several first actions alive when discard variants compete.
            const int width = 128, limit = 6000;
            var frontier = new List<ControlState> { root };
            var seen = new HashSet<string> { root.Key() };
            ControlState fallback = null;
            for (int depth = 0; depth < 8 && frontier.Count > 0 && seen.Count < limit && !budget.StopExpanding; depth++)
            {
                var next = new List<ControlState>();
                foreach (var x in frontier)
                {
                    if (budget.StopExpanding || seen.Count >= limit || next.Count >= 1024) break;
                    foreach (var n in ControlSuccessors(x, constructAvailable, evilAvailable, budget))
                    {
                        if (!budget.Visit() || next.Count >= 1024) break;
                        if (x.Path.Count == 0 &&
                            (meshPrompt && (n.Path[0].Action != ControlAction.MeshSearch ||
                             (offers != null && !offers.Contains(n.Path[0].A))) ||
                             available != null && !available.Contains(n.Path[0].Action)))
                            continue;
                        if (!seen.Add(n.Key())) continue;
                        if (!n.Done) next.Add(n);
                        else if (fallback == null || BetterControlFinish(n, fallback)) fallback = n;
                        if (seen.Count >= limit) break;
                    }
                }
                if (budget.StopExpanding || fallback != null && fallback.HasSchism && fallback.ReshInGrave &&
                    !fallback.HandTrapSpent && (!root.SecondMesh || fallback.Shekhinaga)) break;
                var ranked = next.OrderByDescending(n => n.HasSchism).ThenBy(n => n.HandTrapSpent)
                    .ThenByDescending(n => n.Construct).ThenByDescending(n => n.Has(CardId.ReeshaddollWendi))
                    .ThenByDescending(n => n.Has(CardId.ElShaddollFusion)).ToList();
                frontier = ranked.GroupBy(n => n.Path[0].Action).Select(g => g.First())
                    .Union(ranked).Take(width).ToList();
            }
            return fallback == null ? null : fallback.Path;
        }

        private static bool BetterControlFinish(ControlState candidate, ControlState current)
        {
            if (candidate.HasSchism != current.HasSchism) return candidate.HasSchism;
            if (candidate.HandTrapSpent != current.HandTrapSpent) return !candidate.HandTrapSpent;
            if (candidate.Shekhinaga != current.Shekhinaga) return candidate.Shekhinaga;
            if (candidate.Shekhinaga && candidate.Path[0].Action == ControlAction.MeshSearch &&
                current.Path[0].Action == ControlAction.MeshSearch && candidate.Path[0].A != current.Path[0].A)
                return candidate.Path[0].A == CardId.ElShaddollFusion;
            if (candidate.ReshInGrave != current.ReshInGrave) return candidate.ReshInGrave;
            if (candidate.HasResh != current.HasResh) return candidate.HasResh;
            return candidate.Path.Count < current.Path.Count;
        }

        private static bool HasActivationOffer(MainPhase menu, int id, CardLocation locations, int effect = -1)
        {
            for (int i = 0; i < menu.ActivableCards.Count; i++)
            {
                ClientCard source = menu.ActivableCards[i];
                if (source == null || !source.IsCode(id) || (source.Location & locations) == 0)
                    continue;
                int description = menu.ActivableDescs[i];
                if (effect < 0 || description <= 0 || description == id * 16 + effect)
                    return true;
            }
            return false;
        }

        private static bool HasControlOffer(MainPhase menu, ControlAction action)
        {
            switch (action)
            {
                case ControlAction.MeshSearch:
                    return HasActivationOffer(menu, CardId.ElShaddollMeshachrer, CardLocation.MonsterZone, 1);
                case ControlAction.ActivateLev:
                    return HasActivationOffer(menu, CardId.LevShaddollFusion, CardLocation.Hand | CardLocation.SpellZone, 0);
                case ControlAction.FlipHedgehog:
                    return HasActivationOffer(menu, CardId.ReeshaddollWendikuruhu, CardLocation.MonsterZone, 0);
                case ControlAction.FuseShekhinaga:
                    return HasActivationOffer(menu, CardId.ShaddollFusion, CardLocation.Hand | CardLocation.SpellZone);
                case ControlAction.TributeWind:
                case ControlAction.TributeMesh:
                    return HasActivationOffer(menu, CardId.LevShaddollFusion, CardLocation.SpellZone, 1);
                case ControlAction.VoidSearch:
                    return HasActivationOffer(menu, CardId.VoidUnleashing, CardLocation.Hand | CardLocation.SpellZone, 0);
                case ControlAction.FuseWithMesh:
                case ControlAction.FuseWendikuruhu:
                    return HasActivationOffer(menu, CardId.ElShaddollFusion, CardLocation.Hand | CardLocation.SpellZone);
                default:
                    return false;
            }
        }

        private bool PreparePlanningMenu()
        {
            MainPhase menu = Duel.MainPhase;
            if (!AI.SelectingEffectYn && Duel.Player == 0 && IsMainPhase() &&
                Duel.CurrentChain.Count == 0 && menu != null && !ReferenceEquals(menu, _seenPlanningMenu))
            {
                _decisionBudget = null;
                _seenPlanningMenu = menu;
                _planningMenu = menu;
                _nextOpening = null;
                if (_openingSummonObserved && _openingCommit != null && _openingCommit.NextKey != null)
                {
                    if (_openingCommit.FirstResult == ReadOpeningState().ObservedKey())
                        _nextOpening = _openingCommit.NextKey;
                    else
                        TraceDecision("REPLAN", "Fusion, materials or trigger results changed before the next menu");
                }
                ClearOpeningCommit();
                // A new idle menu proves there is no pending Hedgehog trigger.
                // If the expected Wendi never arrived, release the reservation.
                if (_waitingForLevWendi && !Bot.HasInHand(CardId.ReeshaddollWendi))
                {
                    _waitingForLevWendi = false;
                    TraceDecision("REPLAN", "Wendi was not added before the next idle menu");
                }
            }
            return false;
        }
        private ControlStep NextControlAction(bool meshPrompt=false,IList<ClientCard> offered=null)
        {
            var p=FindControlPlan(meshPrompt,offered,meshPrompt ? null : _planningMenu);
            if(p==null || p.Count==0) return null;
            TraceDecision("GOAP", string.Join(" -> ",p.Select(x=>x.ToString())));
            return p[0];
        }
        private bool CanCommitControlFusion()
        {
            if (!ControlRouteWindow() || !LiveMonster(CardId.ElShaddollConstruct) ||
                !Bot.HasInHand(CardId.ReeshaddollWendi) ||
                !Bot.HasInHandOrInSpellZone(CardId.ElShaddollFusion)) return false;
            return !MustWaitForLevWendiSearch();
        }
        private IList<ClientCard> SelectControlId(IList<ClientCard> cards,int min,int max,int id)
        {
            var picked=cards.Where(c=>c.IsCode(id)).ToList();
            return picked.Count>=Math.Max(1,min)?FillSelection(picked,cards,min,max):null;
        }

        // All policy queries are rebuilt from public current state, not from the original starter.
        // The framework offers legal actions; this bounded route evaluator ranks their strategic purpose.
        private RoutePlan MakeRoute(RouteGoal goal,string reason,params int[] reserved)
        {
            var r=new RoutePlan{Goal=goal,Reason=reason};
            foreach(int id in reserved) r.Reserved.Add(id);
            return r;
        }
        private RoutePlan EvaluateRoute()
        {
            if(HasCriticalBlocker())
                return MakeRoute(RouteGoal.RemoveBlocker,"remove active engine blocker before development");
            if (Duel.Player!=0 || !IsMainPhase() || HasSafeLethalOnBoard())
                return MakeRoute(RouteGoal.Hold,"preserve resources");
            if (FlipEngineLive())
                return MakeRoute(RouteGoal.Hold,"maintain existing flip engine");
            if (!FunctionalWinda())
            {
                // An offered Lev leaves our Normal Set available for a drawn
                // Ariel. Do not assume the activation exists from hand alone.
                // With both starters, lead Knight when the Normal Set is
                // expendable. If Squamata is stopped in the GY, the unused
                // Lev can still send Apkallone to find and discard Grysta.
                if (Duel.Turn == 1 && _planningMenu != null && !LiveLev() &&
                    (Bot.HasInHand(CardId.NaelshaddollAriel) || _normalSpent ||
                     !_planningMenu.SummonableCards.Any(c => c.IsCode(CardId.ArmageddonKnight, CardId.Mathematician))) &&
                    !LiveMonster(CardId.ElShaddollMeshachrer) && !LiveMonster(CardId.ElShaddollConstruct) &&
                    !EffectUsed(CardId.LevShaddollFusion) && CanStartLevPrimaryRoute() &&
                    HasActivationOffer(_planningMenu, CardId.LevShaddollFusion, CardLocation.Hand, 0))
                    return MakeRoute(RouteGoal.LevStart, "Lev before Knight keeps the Normal Set", CardId.LevShaddollFusion);
                if (!_normalSpent && (Bot.HasInHand(CardId.ArmageddonKnight) || Bot.HasInHand(CardId.Mathematician)) &&
                    CanStartArmageddonRoute() &&
                    Bot.HasInDeck(CardId.ShaddollSquamata) && !LiveMonster(CardId.ElShaddollMeshachrer) && !LiveMonster(CardId.ElShaddollConstruct))
                    return MakeRoute(RouteGoal.Knight, "Normal Summon into Mesh",
                        Bot.HasInHand(CardId.ArmageddonKnight) ? CardId.ArmageddonKnight : CardId.Mathematician);
                if (LiveMonster(CardId.ElShaddollMeshachrer) && FindControlPlan()!=null)
                    return MakeRoute(RouteGoal.MeshRecovery,"GOAP control route",CardId.ReeshaddollWendi,CardId.ElShaddollFusion,CardId.ShaddollSchism,CardId.LevShaddollFusion);
                if (LiveMonster(CardId.ElShaddollConstruct) && FindControlPlan()!=null)
                    return MakeRoute(RouteGoal.ConstructControl,"GOAP Construct extension",CardId.ReeshaddollWendi,CardId.ElShaddollFusion,CardId.ShaddollSchism);
                if (!LiveLev() && !LiveMonster(CardId.ElShaddollMeshachrer) && !LiveMonster(CardId.ElShaddollConstruct) &&
                    !EffectUsed(CardId.LevShaddollFusion) && Bot.HasInHand(CardId.LevShaddollFusion) && CanStartLevPrimaryRoute())
                    return MakeRoute(RouteGoal.LevStart,"Apkallone into Mesh",CardId.LevShaddollFusion);
                if (LiveMonster(CardId.ReeshaddollWendikuruhu) && Bot.GetMonsters().Any(c=>c.IsFacedown() && c.IsCode(CardId.NaelshaddollAriel)) && HasArielRecovery())
                    return MakeRoute(RouteGoal.FinishControl,"Ariel restores flip fuel",CardId.ShaddollSchism);
            }
            if (LiveMonster(CardId.ReeshaddollWendikuruhu) && !EffectUsed(CardId.ReeshaddollWendikuruhu) &&
                Bot.GetMonsters().Any(c=>FlipUpControlScore(c)>0) &&
                (Enemy.GetMonsters().Any(IsWorthWendikuruhuInterruption) || Bot.GetMonsters().Any(c=>c.IsFaceup() && FlipDownControlScore(c)>0)))
                return MakeRoute(RouteGoal.FlipEngine,"recurring interaction");
            if (!LiveMonster(CardId.ReeshaddollWendikuruhu) && Bot.Graveyard.Any(c=>c.IsCode(CardId.ReeshaddollWendikuruhu)) &&
                Bot.HasInSpellZone(CardId.ReshShaddollIncarnation) && !EffectUsed(CardId.ReshShaddollIncarnation) && Bot.GetMonsterCount()<5)
                return MakeRoute(RouteGoal.RestoreEngine,"recover flip engine");
            return MakeRoute(RouteGoal.Hold,"preserve resources");
        }
        private RoutePlan CurrentPlan()
        {
            RoutePlan p = EvaluateRoute();
            string key = p.Goal + ":" + p.Reason;
            if (!_lastPlanLogged || key != _lastPlanKey)
            {
                _lastPlanLogged = true; _lastPlanKey = key;
                WindBot.Logger.WriteLine("[Shaddoll/PLAN] " + key + " reserve=" + string.Join(",", p.Reserved));
            }
            return p;
        }
        private void TraceDecision(string category, string message)
        {
            string key = "[Shaddoll/" + category + "] " + message;
            if (_decisionMessages.Add(key)) WindBot.Logger.WriteLine(key);
        }
        private bool LiveMonster(int id)
        {
            return Bot.GetMonsters().Any(c => c.IsCode(id) && c.IsFaceup() && !c.IsDisabled());
        }
        private const int MeshSearchCost = 800;

        private bool ConstructCanClearAttacker()
        {
            NamedCard construct = NamedCard.Get(CardId.ElShaddollConstruct);
            return Duel.Player == 0 && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && construct != null &&
                !DefaultCheckWhetherCardIdIsNegated(CardId.ElShaddollConstruct) &&
                Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack() && c.IsSpecialSummoned &&
                    c.Attack > construct.Attack && !CanClearByOrdinaryBattle(c) && !PendingRemoval(c) &&
                    CanApplyEffect(c, CardType.Monster, CardId.ElShaddollConstruct, EffectUse.Destroy, false)) &&
                !HasLiveEnemyNegate(null, CardType.Monster, true);
        }

        private bool CanRecoverWithDeckFusion()
        {
            // Keep the normal reserve unless Construct can answer a larger attacker this battle.
            // Leave a draw after searching the spell and sending two materials from the Deck.
            return Bot.Deck.Count >= 4 && Bot.GetMonsterCount() < 5 && !FunctionalBoard() &&
                EnemyDeckFusionWindow() && !WindaBlocksFurtherSummon() &&
                !ShouldStopSpecialSummoning(CardLocation.Extra) && !EffectUsed(CardId.ShaddollFusion) &&
                !Bot.HasInHandOrInSpellZone(CardId.ShaddollFusion) && Bot.HasInDeck(CardId.ShaddollFusion) &&
                !DefaultCheckWhetherCardIdIsNegated(CardId.ShaddollFusion) && !DefaultCheckAllAvailableSpellColumnNegated() &&
                Bot.HasInExtra(CardId.ElShaddollConstruct) && ShaddollMainMonsterIds.Any(Bot.HasInDeck) &&
                (Bot.HasInDeck(CardId.BlazingCartesia) || Bot.HasInDeck(CardId.EffectVeiler)) &&
                !HasLiveEnemyNegate(null, CardType.Spell, false) && ConstructCanClearAttacker();
        }

        private bool CanAffordMeshSearch()
        {
            return Bot.LifePoints > 2 * MeshSearchCost ||
                (Bot.LifePoints > MeshSearchCost && CanRecoverWithDeckFusion());
        }

        private bool HasLiveMeshSearch()
        {
            return CanAffordMeshSearch() && DefaultCheckWhetherBotCanSearch() &&
                Bot.GetMonsters().Any(c => c.IsCode(CardId.ElShaddollMeshachrer) && c.IsFaceup() &&
                !DefaultCheckWhetherCardIsNegated(c) && (!_usedMeshSearches.Contains(c) ||
                (Duel.SolvingChainIndex > 0 && PromptIs(CardId.ElShaddollMeshachrer))));
        }
        private bool LiveLev()
        {
            return Bot.GetSpells().Any(c => c.IsCode(CardId.LevShaddollFusion) && c.IsFaceup() && !c.IsDisabled());
        }
        private bool ReservedForRoute(ClientCard c)
        {
            return c != null && CurrentPlan().Reserved.Contains(c.Id) && Bot.Hand.Count(h => h.IsCode(c.Id)) <= 1;
        }
        private bool IsHandTrap(ClientCard c)
        {
            return c.IsCode(CardId.MaxxC, CardId.AshBlossomJoyousSpring, CardId.EffectVeiler, CardId.DrollLockBird,
                CardId.MulcharmyFuwalos, CardId.MulcharmyPurulia);
        }
        private static readonly int[] ShaddollMainMonsterIds =
        {
            CardId.ShaddollSquamata,
            CardId.TohushaddollGrysta,
            CardId.ShaddollHedgehog,
            CardId.ReeshaddollWendi,
            CardId.NaelshaddollAriel,
            CardId.ShaddollDragon,
            CardId.ShaddollBeast
        };

        private static readonly int[] ShaddollSpellTrapIds =
        {
            CardId.LevShaddollFusion,
            CardId.ShaddollFusion,
            CardId.ElShaddollFusion,
            CardId.ShaddollSchism,
            CardId.ReshShaddollIncarnation
        };

        private static readonly int[] ShaddollFusionIds =
        {
            CardId.ElShaddollMeshachrer,
            CardId.ElShaddollConstruct,
            CardId.ElShaddollApkallone,
            CardId.ElShaddollWinda,
            CardId.ElShaddollShekhinaga,
            CardId.ElShaddollAnoyatyllis,
            CardId.ReeshaddollWendikuruhu
        };

        public Shaddoll_2025Executor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            if (AI.Game != null && AI.Game.Connection != null)
                AI.Game.Connection.Disconnected += OnPlannerDisconnected;

            AddExecutor(ExecutorType.GoToEndPhase, PreparePlanningMenu);
            AddExecutor(ExecutorType.GoToBattlePhase, PreparePlanningMenu);
            AddExecutor(ExecutorType.Activate, PreparePlanningMenu);
            AddExecutor(ExecutorType.Summon, PreparePlanningMenu);
            AddExecutor(ExecutorType.SpSummon, PreparePlanningMenu);
            AddExecutor(ExecutorType.MonsterSet, PreparePlanningMenu);
            AddExecutor(ExecutorType.SpellSet, PreparePlanningMenu);
            AddExecutor(ExecutorType.Repos, PreparePlanningMenu);
            // Opponent-turn cards are evaluated first. Each predicate declines
            // redundant responses when the current chain is already covered.
            AddExecutor(ExecutorType.Activate, CardId.MaxxC, () => Bot.Deck.Count > 3 && DefaultCheckWhetherBotCanDraw() && DefaultMaxxC());
            AddExecutor(ExecutorType.Activate, CardId.MulcharmyFuwalos, MulcharmyActivate);
            AddExecutor(ExecutorType.Activate, CardId.MulcharmyPurulia, MulcharmyActivate);
            AddExecutor(ExecutorType.Activate, CardId.DrollLockBird, DrollActivate);
            AddExecutor(ExecutorType.Activate, CardId.AshBlossomJoyousSpring,
                AshBlossomActivate);
            AddExecutor(ExecutorType.Activate, CardId.EffectVeiler, EffectVeilerActivate);
            AddExecutor(ExecutorType.Activate, CardId.ElShaddollShekhinaga, ShekhinagaActivate);
            AddExecutor(ExecutorType.Activate, CardId.ReeshaddollWendikuruhu, WendikuruhuActivate);
            AddExecutor(ExecutorType.Activate, CardId.ShaddollSchism, SchismActivate);
            AddExecutor(ExecutorType.Activate, CardId.ReshShaddollIncarnation, ReshActivate);
            // Route actions use separate Lev executors so the real idle-command
            // scheduler cannot skip a stage. Lev starts first, Mesh searches,
            // Void converts the reveal, and only then may Lev tribute Mesh.
            AddExecutor(ExecutorType.Activate, CardId.LevShaddollFusion, LevPrimaryActivate);
            AddExecutor(ExecutorType.Activate, CardId.ElShaddollMeshachrer, MeshachrerActivate);
            AddExecutor(ExecutorType.Activate, CardId.VoidUnleashing, VoidUnleashingActivate);
            AddExecutor(ExecutorType.Activate, CardId.LevShaddollFusion, LevTributeActivate);

            // Shaddoll and Fusion trigger effects. Selection is owned by the
            // actual resolving chain link. Keep them ahead of optional Quick
            // Fusions so Construct -> Hedgehog finishes the Wendi search before
            // El Shaddoll Fusion is allowed to consume the control materials.
            AddExecutor(ExecutorType.Activate, CardId.ShaddollSquamata, SquamataActivate);
            AddExecutor(ExecutorType.Activate, CardId.ShaddollHedgehog, HedgehogActivate);
            AddExecutor(ExecutorType.Activate, CardId.ReeshaddollWendi, WendiActivate);
            AddExecutor(ExecutorType.Activate, CardId.ShaddollDragon, DragonActivate);
            AddExecutor(ExecutorType.Activate, CardId.ShaddollBeast, BeastActivate);
            AddExecutor(ExecutorType.Activate, CardId.NaelshaddollAriel, ArielActivate);
            AddExecutor(ExecutorType.Activate, CardId.TohushaddollGrysta, TohushaddollGrystaActivate);
            AddExecutor(ExecutorType.Activate, CardId.ElShaddollConstruct, ConstructActivate);
            AddExecutor(ExecutorType.Activate, CardId.ElShaddollApkallone, ApkalloneActivate);
            AddExecutor(ExecutorType.Activate, CardId.ElShaddollWinda, FusionRecoveryActivate);
            AddExecutor(ExecutorType.Activate, CardId.ElShaddollAnoyatyllis, FusionRecoveryActivate);
            AddExecutor(ExecutorType.Activate, CardId.InfernoidEvil, InfernoidEvilActivate);
            AddExecutor(ExecutorType.Activate, CardId.LunalightPerfumeDancer, PerfumeDancerActivate);
            AddExecutor(ExecutorType.Activate, CardId.GranguignolDuskDragon, GranguignolActivate);

            // Flexible Fusion effects and extenders are intentionally after the
            // committed Lev route and its triggers. They remain available on the
            // opponent's turn, where Lev's ignition effects are not legal offers.
            AddExecutor(ExecutorType.MonsterSet, CardId.NaelshaddollAriel, SetArielForLev);
            AddExecutor(ExecutorType.Activate, CardId.ShaddollFusion, ShaddollDeckFusionActivate);
            AddExecutor(ExecutorType.Activate, CardId.ElShaddollFusion, ElShaddollFusionActivate);
            AddExecutor(ExecutorType.Activate, CardId.DracotailFaimena, FaimenaActivate);
            AddExecutor(ExecutorType.Activate, CardId.BlazingCartesia, CartesiaActivate);
            AddExecutor(ExecutorType.Activate, CardId.FusionDeployment, FusionDeploymentActivate);
            AddExecutor(ExecutorType.Activate, CardId.ShaddollFusion, ShaddollFusionActivate);
            AddExecutor(ExecutorType.Activate, CardId.TearlamentsScheiren, ScheirenActivate);
            AddExecutor(ExecutorType.Activate, CardId.ArmageddonKnight, ArmageddonKnightActivate);
            AddExecutor(ExecutorType.Activate, CardId.Mathematician, MathematicianActivate);

            // Establish a flip body only after the non-Normal-Summon starters.
            AddExecutor(ExecutorType.Summon, CardId.ArmageddonKnight, ArmageddonKnightSummon);
            AddExecutor(ExecutorType.Summon, CardId.Mathematician, ArmageddonKnightSummon);
            AddExecutor(ExecutorType.Summon, CardId.BlazingCartesia, CartesiaSummon);
            AddExecutor(ExecutorType.MonsterSet, CardId.ShaddollSquamata, SetShaddollMonster);
            AddExecutor(ExecutorType.MonsterSet, CardId.ShaddollDragon, SetShaddollMonster);
            AddExecutor(ExecutorType.MonsterSet, CardId.ReeshaddollWendi, SetShaddollMonster);
            AddExecutor(ExecutorType.MonsterSet, CardId.ShaddollHedgehog, SetShaddollMonster);
            AddExecutor(ExecutorType.MonsterSet, CardId.NaelshaddollAriel, SetShaddollMonster);
            AddExecutor(ExecutorType.MonsterSet, CardId.ShaddollBeast, SetShaddollMonster);
            AddExecutor(ExecutorType.MonsterSet, CardId.TohushaddollGrysta, SetShaddollMonster);

            AddExecutor(ExecutorType.SpellSet, SetSpellTrap);
            AddExecutor(ExecutorType.Repos, ShaddollMonsterRepos);
            AddExecutor(ExecutorType.MonsterSet, EmergencySet);
        }

        public override bool OnSelectHand()
        {
            return true;
        }

        // Snapshot before resetting turn-local state. This records the actual
        // controller, positions and Schism summons independently of the opener.
        [System.Diagnostics.Conditional("DEBUG")]
        private void TraceOpeningBoard()
        {
            if (!((Duel.Turn == 2 && Duel.Player == 1) || (Duel.Turn == 3 && Duel.Player == 0))) return;
            var field = Bot.GetMonsters().Concat(Bot.GetSpells()).Select(c =>
                c.Id + ":" + (int)c.Location + ":" + c.Position + ":" + (c.IsDisabled() ? 1 : 0) +
                ":" + (_schismBodies.Contains(c) ? 1 : 0));
            WindBot.Logger.DebugWriteLine("[Shaddoll/BOARD] turn=" + (Duel.Turn - 1) +
                " field=" + string.Join(",", field) + " end");
        }

        public override void OnNewTurn()
        {
            _decisionBudget = null;
            if (Duel.Turn <= 1)
            {
                _schismBodies.Clear();
                _enemyExtraOrigin.Clear();
                _properlySummonedFusions.Clear();
            }
            _elFusionWithoutSchism = false;
            base.OnNewTurn();
            TraceOpeningBoard();
            _usedEffects.Clear();
            ClearOpeningCommit();
            _openingCache.Clear();
            _nextOpening = null;
            _scheirenSource = null;
            _scheirenSend = 0;
            _planningMenu = null;
            _seenPlanningMenu = null;
            _usedMeshSearches.Clear();
            _ownDrawOnSummon = false;
            _specialSummonsThisTurn = 0;
            _opponentSpecialSummonsThisTurn = 0;
            _coveredOpponentLink = null;
            _pendingFusionTargetId = 0; _pendingFusionOwnerId = 0;
            _voidOriginalType = _voidRevealedType = 0;
            _pendingReshPayment = false;
            _voidDiscardedMonsterId = 0;
            _shaddollExtraDeckLock = false;
            _incompatibleExtraSummoned = false;
            _pendingExtraSummons.Clear();
            _levTributedMesh = false; _levRecycledWendikuruhu = false; _levTributedApkallone = null;
            _levOpponentTurnBranch = false;
            _levMeshSearchResolved = false;
            _levStarterInterrupted = false;
            _levDumpObserved = false;
            _waitingForLevWendi = false;
            _preferredGraveTrigger = null;
            _levRouteStage = LevRouteStage.None;
            _armageddonRouteStarted = false;
            _armageddonMeshSummoned = false;
            _answeredOpponentBodies.Clear(); _goapCache.Clear();
            _pendingConversion = null;
            _goapVoidStep=null; _goapConstructCommitted=false; _goapWendikuruhuCommitted=false; _goapLevDumpEvil=false;
            _normalSpent = false;
            _lastPlanLogged = false;
            _decisionMessages.Clear();
            _fieldActivations.Clear();
            _formerFieldLinks.Clear();
            _usedEnemyFieldEffects.Clear();
            _lostWinda = false;
            _resolvedFieldEffects.Clear();
            _enemySpentNegateBodies.Clear(); _enemySpentNegateNames.Clear();
            _pendingRemoval.Clear(); _pendingNegation.Clear(); _chosenFusionMaterials.Clear(); _selectedFusionGroup = null; _queuedTargetOwner = 0; _grystaCopyId = 0;
        }

        public override void OnNewPhase()
        {
            _decisionBudget = null;
            _planningMenu = null;
            _nextOpening = null;
            ClearOpeningCommit();
            base.OnNewPhase(); CurrentPlan();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            _decisionBudget = null;
            _planningMenu = null;
            _elFusionWithoutSchism = false;
            base.OnChaining(player, card);
        }
        public override void OnDraw(int player)
        {
            base.OnDraw(player); CurrentPlan();
        }
        public override void OnSelectChain(IList<ClientCard> cards)
        {
            _decisionBudget = null;
            // A chain prompt can still expose the previous idle menu on Duel.
            // A set trap may be unavailable even though it is still face-down.
            _elFusionWithoutSchism = cards != null && cards.Any(c => c.IsCode(CardId.ElShaddollFusion)) &&
                !cards.Any(c => c.IsCode(CardId.ShaddollSchism));
            _seenPlanningMenu = Duel.MainPhase;
            _planningMenu = null;
            base.OnSelectChain(cards); CurrentPlan();
            _preferredGraveTrigger = null;
            if (cards != null && SettingUpHedgehog() &&
                cards.Any(c => c != null && c.Controller == 0 && c.Location == CardLocation.Grave &&
                    c.IsCode(CardId.ElShaddollMeshachrer)))
            {
                _preferredGraveTrigger = cards.FirstOrDefault(c => c != null && c.Controller == 0 &&
                    c.Location == CardLocation.Grave && c.IsCode(CardId.ReeshaddollWendi));
                if (_preferredGraveTrigger != null) return;
            }
            if (cards == null || !Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(CanAnswerGraveTrigger))
                return;
            List<ClientCard> graveTriggers = cards.Where(c => c != null &&
                c.Controller == 0 && c.Location == CardLocation.Grave &&
                IsOrderableGraveTrigger(c)).ToList();
            if (graveTriggers.Count > 1)
                _preferredGraveTrigger = graveTriggers
                    .OrderByDescending(ProtectedGraveTriggerScore)
                    .First();
        }

        // Core applies public confirmations to the field object and clears its ID
        // on a set shuffle. Never retain a second identity after that reset.
        private int KnownOpponentSetId(ClientCard card)
        {
            if (card == null || card.Controller != 1 || !card.IsFacedown() || card.Id <= 0)
                return 0;
            if (card.Location == CardLocation.SpellZone && Enemy.SpellZone.Contains(card))
                return card.Id;
            if (card.Location == CardLocation.MonsterZone && Enemy.MonsterZone.Contains(card))
                return card.Id;
            return 0;
        }

        public override void OnMove(
            ClientCard card,
            int previousControler,
            int previousLocation,
            int currentControler,
            int currentLocation)
        {
            if (card != null && previousLocation == (int)CardLocation.MonsterZone &&
                (currentLocation != (int)CardLocation.MonsterZone || previousControler != currentControler))
            {
                if (Duel.Player == 1 && previousControler == 0 && card.IsCode(CardId.ElShaddollWinda))
                    _lostWinda = true;
                ForgetFieldCopy(card);
                _enemyExtraOrigin.Remove(card);
                _pendingExtraSummons.Remove(card);
            }
            if (card != null && currentControler == 1 && currentLocation == (int)CardLocation.MonsterZone && previousLocation == (int)CardLocation.Extra)
                _enemyExtraOrigin.Add(card);
            if (card != null && currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone &&
                previousLocation == (int)CardLocation.Extra)
            {
                _pendingExtraSummons.Add(card);
                _properlySummonedFusions.Add(card);
                ChainInfo link = Duel.GetCurrentSolvingChainInfo();
                if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.ShaddollSchism))
                    _schismBodies.Add(card);
            }
            if (card != null && (currentLocation == (int)CardLocation.Extra || currentLocation == (int)CardLocation.Deck || currentLocation == (int)CardLocation.Hand))
                _properlySummonedFusions.Remove(card);
            if (card != null && previousLocation == (int)CardLocation.MonsterZone &&
                (currentLocation != (int)CardLocation.MonsterZone || currentControler != previousControler))
                _answeredOpponentBodies.Remove(card);
            if (card != null && currentControler == 0)
            {
                ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
                if (solving != null && solving.ActivatePlayer == 0 && !Duel.IsCurrentSolvingChainNegated())
                {
                    ObserveOpeningMove(solving, card, previousLocation, currentLocation);
#if DEBUG
                    if (Duel.Turn <= 2 && previousLocation != currentLocation && card.Id != 0)
                        WindBot.Logger.DebugWriteLine("[Shaddoll/RESOLVED] " + solving.ActivateId +
                            " -> " + card.Id + " " + (CardLocation)previousLocation + ">" + (CardLocation)currentLocation);
#endif
                    if (IsLevDump(solving) && previousLocation == (int)CardLocation.Extra &&
                        currentLocation == (int)CardLocation.Grave)
                        _levDumpObserved = true;
                    if (CanDevelopArmageddonRoute() && solving.IsActivateCode(CardId.ArmageddonKnight, CardId.Mathematician) &&
                        card.IsCode(CardId.ShaddollSquamata) &&
                        currentLocation == (int)CardLocation.Grave)
                        _armageddonRouteStarted = true;
                    if (_armageddonRouteStarted &&
                        solving.IsActivateCode(CardId.TohushaddollGrysta) &&
                        card.IsCode(CardId.ElShaddollMeshachrer) &&
                        currentLocation == (int)CardLocation.MonsterZone)
                        _armageddonMeshSummoned = true;

                    if (solving.IsActivateCode(CardId.LevShaddollFusion) &&
                        card.IsCode(CardId.ElShaddollApkallone) &&
                        previousLocation == (int)CardLocation.Extra &&
                        currentLocation == (int)CardLocation.Grave)
                        AdvanceLevRoute(LevRouteStage.ApkalloneSent);
                    else if (solving.IsActivateCode(CardId.ElShaddollApkallone) &&
                        card.IsCode(CardId.ShaddollSquamata) &&
                        currentLocation == (int)CardLocation.Grave)
                        AdvanceLevRoute(LevRouteStage.SquamataDiscarded);
                    else if ((solving.IsActivateCode(CardId.ShaddollSquamata) ||
                        (IsLevRouteActive() && solving.IsActivateCode(CardId.ElShaddollApkallone))) &&
                        card.IsCode(CardId.TohushaddollGrysta) &&
                        currentLocation == (int)CardLocation.Grave)
                        AdvanceLevRoute(LevRouteStage.TohushaddollSent);
                    else if (solving.IsActivateCode(CardId.TohushaddollGrysta) &&
                        card.IsCode(CardId.ElShaddollMeshachrer) &&
                        currentLocation == (int)CardLocation.MonsterZone)
                        AdvanceLevRoute(LevRouteStage.MeshachrerSummoned);
                    else if (solving.IsActivateCode(CardId.ElShaddollMeshachrer) &&
                        solving.ActivateLocation == CardLocation.MonsterZone &&
                        currentLocation == (int)CardLocation.Hand)
                    {
                        RecordMeshSearch(solving);
                        _levMeshSearchResolved = true;
                        if (card.IsCode(CardId.VoidUnleashing))
                            AdvanceLevRoute(LevRouteStage.VoidSearched);
                    }
                    else if (solving.IsActivateCode(CardId.LevShaddollFusion) &&
                        card.IsCode(CardId.ElShaddollConstruct) &&
                        currentLocation == (int)CardLocation.MonsterZone)
                        AdvanceLevRoute(LevRouteStage.ConstructSummoned);
                    else if (solving.IsActivateCode(CardId.ElShaddollConstruct) &&
                        card.IsCode(CardId.ShaddollHedgehog) &&
                        currentLocation == (int)CardLocation.Grave)
                    {
                        _waitingForLevWendi = true;
                        AdvanceLevRoute(LevRouteStage.HedgehogSent);
                    }
                    else if (solving.IsActivateCode(CardId.ShaddollHedgehog) &&
                        card.IsCode(CardId.ReeshaddollWendi) &&
                        currentLocation == (int)CardLocation.Hand)
                    {
                        _waitingForLevWendi = false;
                        AdvanceLevRoute(LevRouteStage.WendiReady);
                    }
                    else if (solving.IsActivateCode(CardId.VoidUnleashing) &&
                        card.IsCode(CardId.ElShaddollFusion, CardId.ShaddollSchism) &&
                        currentLocation == (int)CardLocation.Hand &&
                        Bot.HasInHandOrInSpellZone(CardId.ElShaddollFusion) &&
                        Bot.HasInHandOrInSpellZone(CardId.ShaddollSchism))
                        AdvanceLevRoute(LevRouteStage.ControlSpellsReady);
                    else if (solving.IsActivateCode(CardId.ElShaddollFusion) &&
                        card.IsCode(CardId.ReeshaddollWendikuruhu) &&
                        currentLocation == (int)CardLocation.MonsterZone)
                        AdvanceLevRoute(LevRouteStage.WendikuruhuSummoned);
                    else if (solving.IsActivateCode(CardId.NaelshaddollAriel) &&
                        card.IsCode(CardId.ShaddollSquamata) &&
                        currentLocation == (int)CardLocation.MonsterZone)
                        AdvanceLevRoute(LevRouteStage.ControlShellPrepared);
                }
            }
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (Duel.SolvingChainIndex == 0 && IsMainPhase()) CurrentPlan();
        }

        public override void OnChainEnd()
        {
            _decisionBudget = null;
            _planningMenu = null;
            _preferredGraveTrigger = null;
            ReconcilePlannedChain();
            if (_scheirenSource != null)
            {
                TraceDecision("REPLAN", "Scheiren chain ended; use observed grave and remaining offers");
                _scheirenSource = null;
                _scheirenSend = 0;
            }
            // A negated activation can skip the solved callback.
            foreach (ChainInfo link in Duel.CurrentChainInfo)
                RecordEnemyFieldUse(link);
            _formerFieldLinks.Clear();
            _elFusionWithoutSchism = false;
            base.OnChainEnd();
            _wendikuruhuFlipped.Clear();
            _wendikuruhuFlipDownPrompt = false;
            _pendingConversion = null;
            _goapVoidStep=null; _goapConstructCommitted=false; _goapWendikuruhuCommitted=false; _goapLevDumpEvil=false;
            // If Hedgehog resolved without adding Wendi (negated or no longer
            // available), release the planned wait so legal fallback Fusions
            // can be reconsidered instead of deadlocking the turn.
            if (_waitingForLevWendi && !Bot.HasInHand(CardId.ReeshaddollWendi) &&
                (EffectUsed(CardId.ShaddollHedgehog) ||
                 !Bot.HasInDeck(CardId.ReeshaddollWendi) ||
                 !Bot.Graveyard.Any(c => c.IsCode(CardId.ShaddollHedgehog))))
            {
                if (_levRouteStage == LevRouteStage.HedgehogSent)
                    _levRouteStage = LevRouteStage.ConstructSummoned;
                _waitingForLevWendi = false;
            }
            _coveredOpponentLink = null;
            _pendingFusionTargetId = 0; _pendingFusionOwnerId = 0;
            _voidOriginalType = _voidRevealedType = 0;
            _pendingReshPayment = false;
            _levTributedMesh = false; _levRecycledWendikuruhu = false; _levTributedApkallone = null;
            _pendingRemoval.Clear(); _pendingNegation.Clear(); _chosenFusionMaterials.Clear(); _selectedFusionGroup = null; _grystaCopyId = 0; _queuedTargetOwner = 0;
            CurrentPlan();
        }

        private void RecordMeshSearch(ChainInfo link)
        {
            // A chain can still resolve after its source was set or left the field.
            if (link != null && link.ActivatePlayer == 0 && link.ActivateLocation == CardLocation.MonsterZone &&
                link.RelatedCard != null && !_formerFieldLinks.Contains(link))
                _usedMeshSearches.Add(link.RelatedCard);
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            base.OnPosChange(card, previousPosition, currentPosition);
            if (card != null && (currentPosition & (int)CardPosition.FaceDown) != 0)
            {
                ForgetFieldCopy(card);
            }
        }

        private void ForgetFieldCopy(ClientCard card)
        {
            _usedMeshSearches.Remove(card);
            _schismBodies.Remove(card);
            _resolvedFieldEffects.Remove(card);
            _enemySpentNegateBodies.Remove(card);
            _fieldActivations.Remove(card);
            foreach (ChainInfo link in Duel.CurrentChainInfo)
                if (object.ReferenceEquals(link.RelatedCard, card))
                    _formerFieldLinks.Add(link);
        }

        private bool RecordEnemyFieldUse(ChainInfo link)
        {
            if (link == null || link.ActivatePlayer != 1 || link.ActivateLocation != CardLocation.MonsterZone)
                return false;
            // Shared limits survive a change of zone. A copy's history does not.
            if (link.ActivateDescription > 0)
                _usedEnemyFieldEffects.Add(link.ActivateDescription);
            ClientCard card = link.RelatedCard;
            if (card == null || card.Controller != 1 || card.Location != CardLocation.MonsterZone ||
                !card.IsFaceup() || _formerFieldLinks.Contains(link)) return false;
            HashSet<int> uses;
            if (!_fieldActivations.TryGetValue(card, out uses))
                _fieldActivations.Add(card, uses = new HashSet<int>());
            uses.Add(link.ActivateDescription);
            return true;
        }

        private string FieldUseTrace(ClientCard card)
        {
            if (card.Location != CardLocation.MonsterZone) return string.Empty;
            HashSet<int> uses;
            return _fieldActivations.TryGetValue(card, out uses)
                ? " observed=" + string.Join("/", uses.OrderBy(id => id)) : " unseen";
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && !Duel.IsCurrentSolvingChainNegated() &&
                link.IsActivateCode(CardId.MaxxC, CardId.MulcharmyFuwalos, CardId.MulcharmyPurulia))
                _ownDrawOnSummon = true;
            if (RecordEnemyFieldUse(link))
            {
                if (!Duel.IsCurrentSolvingChainNegated())
                    _resolvedFieldEffects.Add(link.RelatedCard);
                // A narrow inference: a field quick negate responding directly to our qualifying effect.
                // Never mark a multifunction card's search/recovery as a spent negate merely because it activated.
                var links = Duel.CurrentChainInfo.ToList();
                int idx = links.IndexOf(link);
                string t = EffectText(link.RelatedCard).Replace('’', '\'');
                if (idx > 0 && links[idx-1].ActivatePlayer == 0 && links[idx-1].RelatedCard != null &&
                    t.Contains("quick effect") && t.Contains("negate the activation") &&
                    t.Contains("when a special summoned monster activates its effect") &&
                    links[idx-1].ActivateLocation == CardLocation.MonsterZone && links[idx-1].RelatedCard.IsSpecialSummoned)
                {
                    _enemySpentNegateBodies.Add(link.RelatedCard);
                    if (t.Contains("once per turn")) _enemySpentNegateNames.Add(link.RelatedCard.Id);
                }
            }
        }

        public override void OnSpSummoned()
        {
            if (Duel.LastSummonPlayer == 0)
            {
                _specialSummonsThisTurn++;
                foreach (var card in Duel.LastSummonedCards)
                {
                    if (card == null || card.Controller != 0 ||
                        (!_pendingExtraSummons.Remove(card) && card.LastLocation != CardLocation.Extra)) continue;
                    if (card.IsFaceup() && card.HasSetcode(ShaddollSetcode)) continue;
                    _incompatibleExtraSummoned = true;
                    _nextOpening = null;
                }
            }
            else if (Duel.LastSummonPlayer == 1)
                _opponentSpecialSummonsThisTurn++;
            base.OnSpSummoned();
            CurrentPlan();
        }

        public override IList<ClientCard> OnSelectCard(
            IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            _decisionBudget = null;
            if (cards == null || cards.Count == 0)
                return base.OnSelectCard(cards, min, max, hint, cancelable);
            CurrentPlan();

            if (_pendingReshPayment && hint == HintMsg.Remove && Duel.SolvingChainIndex == 0 &&
                cards.All(c => c.Controller == 0 && c.Location == CardLocation.Grave))
            {
                _pendingReshPayment = false;
                return SelectControlId(cards, min, max, CardId.ElShaddollMeshachrer) ??
                    SelectByScore(cards, min, max, ReshCostScore);
            }

            // Grysta requests a copy and any inherited target before its chain link exists.
            if (Duel.SolvingChainIndex == 0 && _queuedTargetOwner == CardId.TohushaddollGrysta)
            {
                if (_grystaCopyId == 0 && hint == HintMsg.Target &&
                    cards.All(c => c.Controller == 0 && c.Location == CardLocation.Grave && c.HasType(CardType.Flip)))
                {
                    var preferred = cards.Where(c => CopyAnswersBlocker(c.Id) && CopyEffectValue(c.Id) > 0).ToList();
                    var selected = preferred.Count >= Math.Max(1, min) ? FillSelection(preferred, cards, min, max) :
                        SelectByScore(cards, min, max, FlipCopyScore);
                    if (selected.Count > 0)
                    {
                        _grystaCopyId = selected[0].Id;
                        TraceDecision("COPY", _grystaCopyId.ToString());
                        if (_grystaCopyId != CardId.ShaddollDragon && _grystaCopyId != CardId.ShaddollSquamata &&
                            _grystaCopyId != CardId.NaelshaddollAriel)
                            _queuedTargetOwner = 0;
                    }
                    return selected;
                }
                if (_grystaCopyId == CardId.NaelshaddollAriel && (hint == HintMsg.SpSummon || hint == HintMsg.Target) &&
                    cards.All(c => c.Controller == 0 && c.Location == CardLocation.Removed))
                {
                    _queuedTargetOwner = 0;
                    return SelectByScore(cards, min, max, ArielRevivalScore);
                }
            }

            // Squamata can target either field, including when copied by Grysta.
            if (_queuedTargetOwner != 0 && Duel.SolvingChainIndex == 0)
            {
                int queued = _queuedTargetOwner;
                int action = queued == CardId.TohushaddollGrysta ? _grystaCopyId : queued;
                bool negate = action == CardId.ElShaddollApkallone;
                bool squamata = action == CardId.ShaddollSquamata && (hint == HintMsg.Destroy || hint == HintMsg.Target) &&
                    cards.All(c => c.Location == CardLocation.MonsterZone);
                bool dragon = action == CardId.ShaddollDragon && cards.All(c => c.Controller == 1) &&
                    (hint == HintMsg.Target || hint == HintMsg.Destroy || hint == HintMsg.ReturnToHand);
                if (squamata || dragon || (negate && (hint == HintMsg.Disable || hint == HintMsg.Target)))
                {
                    _queuedTargetOwner = 0;
                    return SelectCoordinatedTarget(cards, min, max, negate, cancelable, false, queued);
                }
            }

            // SelectSubGroup issues repeated SelectUnselect packets after the
            // original chain owner is no longer available through PromptIs.
            // _voidRevealedType stays live until chain end and identifies every
            // search/discard step of the same Void resolution.
            if (PromptIs(CardId.VoidUnleashing) || (_voidRevealedType != 0 && GetPromptOwnerId() == 0))
            {
                if (hint == HintMsg.AddToHand)
                {
                    if (cards.All(c=>c.IsCode(CardId.InfernoidEvil))) return SelectIds(cards,min,max,CardId.InfernoidEvil);
                    if(_goapVoidStep!=null)
                    {
                        var planned=cards.Where(c=>(c.IsCode(_goapVoidStep.B) || c.IsCode(_goapVoidStep.C)) &&
                            (_voidRevealedType & GetBaseType(c))==0).OrderByDescending(VoidSearchScore).ToList();
                        if(planned.Count>=Math.Max(1,min))
                        {
                            var picked=planned.Take(max).ToList();
                            foreach(var c in picked) _voidRevealedType|=GetBaseType(c);
                            return picked;
                        }
                    }
                    return SelectVoidSearch(cards, min, max);
                }
                if (hint == HintMsg.Discard)
                {
                    IList<ClientCard> selected = _goapVoidStep==null ? null : SelectControlId(cards,min,max,_goapVoidStep.D);
                    if(selected==null) selected=SelectByScore(cards,min,max,VoidDiscardScore);
                    ClientCard discarded = selected.FirstOrDefault();
                    _voidDiscardedMonsterId = discarded != null && IsShaddollMonster(discarded)
                        ? discarded.Id : 0;
                    return selected;
                }
            }

            if (PromptIs(CardId.ShaddollSchism) && cards.All(c => c.Controller == 1) &&
                (hint == HintMsg.ToGrave || hint == HintMsg.Target))
                return SelectCoordinatedTarget(cards, min, max, false, cancelable, true);

            if (PromptIs(CardId.LevShaddollFusion))
            {
                if (hint == HintMsg.ToGrave && cards.All(c => c.Location == CardLocation.Extra))
                {
                    if(_goapLevDumpEvil)
                    {
                        var pick=SelectControlId(cards,min,max,CardId.InfernoidEvil);
                        if(pick!=null) return pick;
                    }
                    return SelectByScore(cards, min, max, LevDumpScore);
                }
                if (hint == HintMsg.SpSummon)
                    return SelectFusionTarget(cards, min, max, CardId.LevShaddollFusion);
            }

            if (PromptIs(CardId.FusionDeployment))
            {
                if (hint == HintMsg.Confirm)
                    return SelectIds(cards, min, max, CardId.GranguignolDuskDragon);
                if (hint == HintMsg.SpSummon)
                    return SelectIds(cards, min, max, CardId.BlazingCartesia);
            }

            if (IsFusionPromptOwner())
            {
                if (hint == HintMsg.SpSummon && cards.Any(c => c.Location == CardLocation.Extra))
                    return SelectFusionTarget(cards, min, max, GetPromptOwnerId());
                if (hint == HintMsg.FusionMaterial ||
                    (PromptIs(CardId.TohushaddollGrysta) && hint == HintMsg.Remove))
                    return SelectPlannedMaterials(cards, min, max);
            }

            if (PromptIs(CardId.ElShaddollMeshachrer))
            {
                if (hint == HintMsg.AddToHand)
                {
                    // A search prompt belongs to the resolving Mesh, even if the
                    // host has not sent the resulting move to hand yet.
                    RecordMeshSearch(Duel.GetCurrentSolvingChainInfo());
                    // The cost has already been paid. Recheck the board and the actual offer.
                    if (Bot.LifePoints <= MeshSearchCost && CanRecoverWithDeckFusion())
                    {
                        var fusion = SelectControlId(cards, min, max, CardId.ShaddollFusion);
                        if (fusion != null) return fusion;
                    }
                    ControlStep step=NextControlAction(true,cards);
                    if(step!=null && step.Action==ControlAction.MeshSearch)
                    {
                        var pick=SelectControlId(cards,min,max,step.A);
                        if(pick!=null) return pick;
                        TraceDecision("GOAP","Mesh search offer changed; fallback");
                    }
                    return SelectByScore(cards,min,max,MeshSearchScore);
                }
                if (hint == HintMsg.SpSummon)
                {
                    // A lower chain link must not move Hedgehog out of the
                    // grave before its search trigger can be offered.
                    if (_waitingForLevWendi && !EffectUsed(CardId.ShaddollHedgehog) &&
                        !Bot.HasInHand(CardId.ReeshaddollWendi) && cards.Any(c => !c.IsCode(CardId.ShaddollHedgehog)))
                        return SelectByScore(cards, min, max, c => c.IsCode(CardId.ShaddollHedgehog) ? -1000 : RevivalScore(c));
                    if (SettingUpHedgehog() && cards.Any(c => c.IsCode(CardId.ReeshaddollWendi)))
                        return SelectControlId(cards, min, max, CardId.ReeshaddollWendi);
                    return SelectByScore(cards, min, max, RevivalScore);
                }
            }

            if (PromptIs(CardId.ElShaddollApkallone))
            {
                if (hint == HintMsg.Disable || hint == HintMsg.Target)
                    return SelectCoordinatedTarget(cards, min, max, true, cancelable);
                if (hint == HintMsg.AddToHand)
                    return SelectByScore(cards, min, max, ApkalloneSearchScore);
                if (hint == HintMsg.Discard)
                    return SelectByScore(cards, min, max, ApkalloneDiscardScore);
            }

            if (PromptIs(CardId.ReshShaddollIncarnation))
            {
                if (hint == HintMsg.SpSummon || hint == HintMsg.Target)
                    return SelectByScore(cards, min, max, RevivalScore);
                if (hint == HintMsg.Remove)
                    return SelectByScore(cards, min, max, ReshCostScore);
                if (hint == HintMsg.PosChange || hint == HintMsg.Position)
                {
                    if (cards.Any(c => c.Controller == 0 && c.IsFacedown()))
                        return SelectByScore(cards, min, max, FlipUpScore);
                    return SelectByScore(cards, min, max, ResetFlipScore);
                }
            }

            if (PromptIs(CardId.InfernoidEvil) && hint == HintMsg.AddToHand)
                return SelectIds(cards, min, max, CardId.VoidUnleashing);

            if (PromptIs(CardId.ElShaddollConstruct) && hint == HintMsg.ToGrave)
            {
                var opening=OpeningChoice(CardId.ElShaddollConstruct,cards,min,max);if(opening!=null)return opening;
                if (ControlRouteWindow() && LiveMonster(CardId.ElShaddollConstruct))
                {
                    // Mesh can revive the earlier Void discard in this very
                    // chain. Do not count that monster as Schism's DARK.
                    if (Bot.HasInHand(CardId.ReeshaddollWendi) && Bot.HasInExtra(CardId.ElShaddollWinda) &&
                        Bot.HasInHandOrInSpellZone(CardId.ShaddollSchism) &&
                        !Bot.Graveyard.Any(c => c.IsMonster() && c.HasAttribute(CardAttribute.Dark) &&
                            !c.IsCode(_voidDiscardedMonsterId)))
                    {
                        var dark = cards.FirstOrDefault(c => c.IsCode(CardId.ShaddollBeast)) ??
                            cards.FirstOrDefault(c => c.IsCode(CardId.ShaddollHedgehog, CardId.ShaddollDragon));
                        if (dark != null) return SelectControlId(cards, min, max, dark.Id);
                    }
                    // A drawn Hedgehog cannot be sent from Deck. Resolve the
                    // current prompt using the live plan, without the idle menu.
                    var path = FindControlPlan();
                    if (path != null && path.Count > 0)
                    {
                        int send = path[0].Action == ControlAction.ConstructHedgehog ? CardId.ShaddollHedgehog :
                            path[0].Action == ControlAction.ConstructResh ? CardId.ReshShaddollIncarnation : 0;
                        var selected = send == 0 ? null : SelectControlId(cards, min, max, send);
                        if (selected != null)
                        {
                            TraceDecision("GOAP", string.Join(" -> ", path.Select(x => x.ToString())));
                            return selected;
                        }
                    }
                    int id=!Bot.HasInHand(CardId.ReeshaddollWendi) && !EffectUsed(CardId.ShaddollHedgehog) &&
                        Bot.HasInDeck(CardId.ReeshaddollWendi) ? CardId.ShaddollHedgehog :
                        !Bot.HasInHandOrInSpellZone(CardId.ReshShaddollIncarnation) &&
                        !Bot.Graveyard.Any(c=>c.IsCode(CardId.ReshShaddollIncarnation)) ? CardId.ReshShaddollIncarnation : CardId.ShaddollHedgehog;
                    if (id!=CardId.ShaddollHedgehog || !EffectUsed(id))
                    {
                        var pick=SelectControlId(cards,min,max,id);
                        if(pick!=null) return pick;
                    }
                }
                return SelectByScore(cards,min,max,ConstructSendScore);
            }

            if (PromptIs(CardId.GranguignolDuskDragon) && hint == HintMsg.ToGrave)
                return SelectByScore(cards, min, max, LevDumpScore);

            if (PromptIs(CardId.ShaddollSquamata))
            {
                if (hint == HintMsg.ToGrave)
                {
                    if (cards.Any(c => c.IsCode(CardId.TohushaddollGrysta)) && CanSendGrystaForControl())
                    {
                        TraceDecision("GUIDE", "Squamata -> Grysta for control; recheck Fusion offer");
                        return SelectControlId(cards, min, max, CardId.TohushaddollGrysta);
                    }
                    return OpeningChoice(CardId.ShaddollSquamata,cards,min,max) ?? SelectByScore(cards,min,max,SquamataSendScore);
                }
                if (hint == HintMsg.Destroy || hint == HintMsg.Target)
                    return SelectCoordinatedTarget(cards, min, max, false, cancelable);
            }

            if (PromptIs(CardId.ShaddollHedgehog))
            {
                if (hint == HintMsg.AddToHand)
                {
                    bool monstersOnly = cards.All(c => c.IsMonster());
                    if (!monstersOnly && SettingUpHedgehog() && SetMonster(CardId.ReeshaddollWendi) &&
                        cards.Any(c => c.IsCode(CardId.ShaddollFusion)))
                        return SelectControlId(cards, min, max, CardId.ShaddollFusion);
                    if(monstersOnly){var opening=OpeningChoice(CardId.ShaddollHedgehog,cards,min,max);if(opening!=null)return opening;}
                    if(monstersOnly && ControlRouteWindow() && !Bot.HasInHand(CardId.ReeshaddollWendi) &&
                        (LiveMonster(CardId.ElShaddollMeshachrer) || LiveMonster(CardId.ElShaddollConstruct)))
                    {
                        var pick=SelectControlId(cards,min,max,CardId.ReeshaddollWendi);
                        if(pick!=null) return pick;
                    }
                    return SelectByScore(cards, min, max,
                        monstersOnly ? (Func<ClientCard, int>)HedgehogMonsterSearchScore : ShaddollSearchScore);
                }
            }

            if (PromptIs(CardId.Mathematician) && hint == HintMsg.ToGrave &&
                cards.All(c => c.Controller == 0 && c.Location == CardLocation.Deck))
                return SelectByScore(cards, min, max, c => SourceLevel(c.Id) <= 4 ? ArmageddonSendScore(c) : -1000);

            if (PromptIs(CardId.ArmageddonKnight) && hint == HintMsg.ToGrave)
                return SelectByScore(cards, min, max, ArmageddonSendScore);

            if (PromptIs(CardId.ReeshaddollWendi) && hint == HintMsg.SpSummon)
            {
                if (SettingUpHedgehog() && !EffectUsed(CardId.ShaddollHedgehog) && Bot.HasInDeck(CardId.ShaddollFusion) &&
                    cards.Any(c => c.IsCode(CardId.ShaddollHedgehog)))
                    return SelectControlId(cards, min, max, CardId.ShaddollHedgehog);
                if (Duel.Player == 1 && LiveMonster(CardId.ElShaddollShekhinaga) &&
                    LiveMonster(CardId.ReeshaddollWendikuruhu) && cards.Any(c => c.IsCode(CardId.ShaddollDragon)))
                    return SelectControlId(cards, min, max, CardId.ShaddollDragon);
                return OpeningChoice(CardId.ReeshaddollWendi,cards,min,max) ?? SelectByScore(cards,min,max,WendiSummonScore);
            }

            if (PromptIs(CardId.ShaddollDragon) &&
                (hint == HintMsg.Destroy || hint == HintMsg.ReturnToHand || hint == HintMsg.Target))
                return SelectCoordinatedTarget(cards, min, max, false, cancelable);

            if (PromptIs(CardId.NaelshaddollAriel))
            {
                if (hint == HintMsg.Remove)
                    return SelectArielTargets(cards, min, max);
                if (hint == HintMsg.SpSummon || (hint == HintMsg.Target && cards.All(c=>c.Location==CardLocation.Removed)))
                    return SelectByScore(cards, min, max, ArielRevivalScore);
            }

            ChainInfo flip = Duel.GetCurrentSolvingChainInfo();
            if (flip != null && flip.ActivatePlayer == 0 && flip.ActivateLocation == CardLocation.MonsterZone)
            {
                int effect = flip.IsActivateCode(CardId.TohushaddollGrysta) ? _grystaCopyId : flip.ActivateId;
                if (effect == CardId.ShaddollBeast && (hint == HintMsg.Discard || hint == HintMsg.ToGrave || hint == 0) &&
                    cards.All(c => c.Controller == 0 && c.Location == CardLocation.Hand))
                    return SelectByScore(cards, min, max, DiscardScore);
                if (flip.IsActivateCode(CardId.TohushaddollGrysta))
                {
                    if (effect == CardId.ReeshaddollWendi && hint == HintMsg.SpSummon)
                        return SelectByScore(cards, min, max, WendiSummonScore);
                    if (effect == CardId.ShaddollHedgehog && hint == HintMsg.AddToHand)
                        return SelectByScore(cards, min, max, ShaddollSearchScore);
                }
            }

            if (PromptIs(CardId.ReeshaddollWendikuruhu) || _wendikuruhuFlipDownPrompt)
            {
                if (hint == HintMsg.PosChange || hint == HintMsg.Position ||
                    (hint == HintMsg.Target && cards.All(c => c.Location == CardLocation.MonsterZone)))
                {
                    if (cards.All(c => c.IsFacedown()))
                    {
                        IList<ClientCard> selected = SelectUsefulFlips(cards, min, max, FlipUpControlScore);
                        foreach (ClientCard c in selected) _wendikuruhuFlipped.Add(c);
                        return selected;
                    }
                    _wendikuruhuFlipDownPrompt = false;
                    List<ClientCard> good = cards.Where(c => !_wendikuruhuFlipped.Contains(c) && FlipDownControlScore(c) > 0)
                        .OrderByDescending(FlipDownControlScore).Take(max).ToList();
                    if (good.Count >= min || cancelable) return good.Count >= min ? good : new List<ClientCard>();
                    // The script requires at least one card after Yes. If the
                    // predicted pool differs, preserve our Fusion engines first.
                    return cards.OrderByDescending(c => c.Controller == 1 ? 2 :
                        c.IsCode(CardId.ReeshaddollWendikuruhu, CardId.ElShaddollWinda) ? 0 : 1)
                        .ThenByDescending(FlipDownControlScore).Take(min).ToList();
                }
                if (hint == HintMsg.AddToHand || hint == HintMsg.Target)
                    return SelectByScore(cards, min, max, ShaddollRecoveryScore);
            }

            if (PromptIs(CardId.ElShaddollShekhinaga) && (hint == HintMsg.ToGrave || hint == HintMsg.Discard))
                return SelectByScore(cards, min, max, DiscardScore);

            if (IsFusionRecoveryPrompt() && (hint == HintMsg.AddToHand || hint == HintMsg.Target))
                return SelectByScore(cards, min, max, SpellTrapRecoveryScore);

            if (PromptIs(CardId.TearlamentsScheiren) && hint == HintMsg.ToGrave)
            {
                if (_scheirenSource != null && _scheirenSend != 0 &&
                    ReferenceEquals(_scheirenSource, Duel.GetCurrentSolvingChainInfo()?.RelatedCard))
                {
                    // A hand response can draw a new starter before the send.
                    if (CanLockIncomingSummons() && !EffectUsed(CardId.ShaddollSquamata) &&
                        !EffectUsed(CardId.TohushaddollGrysta) && Bot.HasInDeck(CardId.TohushaddollGrysta) &&
                        cards.Any(c => c.IsCode(CardId.ShaddollSquamata)))
                        _scheirenSend = CardId.ShaddollSquamata;
                    var picked = SelectControlId(cards, min, max, _scheirenSend);
                    _scheirenSend = 0;
                    if (picked != null) return picked;
                    TraceDecision("REPLAN", "Scheiren send unavailable; rank current offer");
                }
                return SelectByScore(cards, min, max, ScheirenSendScore);
            }

            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectFusionMaterial(IList<ClientCard> cards, int min, int max)
        {
            if (cards != null && cards.Count > 0 && IsFusionPromptOwner()) return SelectPlannedMaterials(cards, min, max);
            return base.OnSelectFusionMaterial(cards, min, max);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.ShaddollSchism, 0))
            {
                NamedCard summoned = NamedCard.Get(_pendingFusionTargetId);
                return summoned != null && Enemy.GetMonsters().Any(c => CanCreditSchismRemoval(c) && (c.Attribute & summoned.Attribute) != 0 && SchismRemovalScore(c)>0);
            }
            if (desc == Util.GetStringId(CardId.ReeshaddollWendikuruhu, 2))
            {
                // The Lua script excludes every monster flipped by the first step.
                // Never answer Yes based on those newly revealed Flip monsters.
                _wendikuruhuFlipDownPrompt = Bot.GetMonsters().Concat(Enemy.GetMonsters())
                    .Any(c => !_wendikuruhuFlipped.Contains(c) && FlipDownControlScore(c) > 0);
                return _wendikuruhuFlipDownPrompt;
            }
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int flipUp = options.IndexOf(Util.GetStringId(CardId.ReshShaddollIncarnation, 2));
            if (flipUp >= 0 && Bot.GetMonsters().Any(IsUsefulFacedownFlip))
                return flipUp;
            int reset = options.IndexOf(Util.GetStringId(CardId.ReshShaddollIncarnation, 3));
            if (reset >= 0 && Bot.GetMonsters().Any(c=>c.IsFaceup() && c.IsCode(CardId.TohushaddollGrysta) && HasCopyFuel())) return reset;
            if (flipUp >= 0) return flipUp;
            if (reset >= 0) return reset; // mandatory resolution fallback
            return base.OnSelectOption(options);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (cardId == CardId.ElShaddollWinda && PromptIs(CardId.ReshShaddollIncarnation) &&
                positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            // Lev sets the summoned Fusion's ATK to 0 after this prompt. Keep
            // that combo body out of Attack Position even though card data still
            // contains its printed ATK here.
            if (PromptIs(CardId.LevShaddollFusion) && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            if (cardId == CardId.ElShaddollConstruct && PromptIs(CardId.ShaddollFusion) &&
                Bot.LifePoints <= MeshSearchCost && positions.Contains(CardPosition.FaceUpAttack) &&
                ConstructCanClearAttacker())
                return CardPosition.FaceUpAttack;
            // Ariel's revived Squamata is Wendikuruhu's required Flip fuel.
            // Leaving it face-up makes that interruption legally unusable on
            // an otherwise empty board.
            if (PromptIs(CardId.NaelshaddollAriel) && cardId == CardId.ShaddollSquamata &&
                Bot.HasInMonstersZone(CardId.ReeshaddollWendikuruhu) &&
                positions.Contains(CardPosition.FaceDownDefence))
                return CardPosition.FaceDownDefence;
            if (ShaddollMainMonsterIds.Contains(cardId) && positions.Contains(CardPosition.FaceDownDefence))
                return CardPosition.FaceDownDefence;

            NamedCard data = NamedCard.Get(cardId);
            if (data != null && positions.Contains(CardPosition.FaceUpDefence))
            {
                if (positions.Contains(CardPosition.FaceUpAttack) &&
                    Enemy.GetMonsters().Any(c => c.IsAttack() && ReflectedBattle(c)))
                {
                    int attackHit = ProjectedBattleDamage(data.Attack, true);
                    int defenceHit = ProjectedBattleDamage(data.Defense, false);
                    if (attackHit != defenceHit)
                        return attackHit < defenceHit ? CardPosition.FaceUpAttack : CardPosition.FaceUpDefence;
                }
                int strongestEnemy = Enemy.GetMonsters()
                    .Where(c => c.IsFaceup())
                    .Select(c => c.GetDefensePower())
                    .DefaultIfEmpty(0)
                    .Max();
                int expectedDamage = Math.Max(0, strongestEnemy - data.Attack);
                bool lethalExposure = Bot.LifePoints > 0 && expectedDamage >= Bot.LifePoints;
                bool lowAttackUtility = data.Attack <= 1000 || cardId == CardId.ReeshaddollWendikuruhu;
                if (lethalExposure || lowAttackUtility)
                    return CardPosition.FaceUpDefence;
            }
            if (positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            return base.OnSelectPosition(cardId, positions);
        }

        private bool MulcharmyActivate()
        {
            if (Bot.Deck.Count <= 3 || !DefaultCheckWhetherBotCanDraw()) return false;
            // A hand response to Scheiren can summon before Scheiren reaches
            // our field. Use the public activation location, never a hand ID.
            bool handResponse = Card.IsCode(CardId.MulcharmyPurulia) &&
                Duel.Player == 0 && Duel.LastChainPlayer == 1 && Duel.SolvingChainIndex == 0 &&
                Duel.CurrentChainInfo.Count >= 2 &&
                Duel.CurrentChainInfo.Last().ActivateLocation == CardLocation.Hand &&
                Duel.CurrentChainInfo.Any(l => l.ActivatePlayer == 0 &&
                    l.IsActivateCode(CardId.TearlamentsScheiren) && l.ActivateLocation == CardLocation.Hand);
            if ((!handResponse && Duel.Player != 1) || Duel.Phase > DuelPhase.Main1 || Bot.GetFieldCount()>0 ||
                DefaultCheckWhetherCardIsNegated(Card))
                return false;
            int used = 0;
            if (_usedEffects.Contains(CardId.MulcharmyFuwalos)) used++;
            if (_usedEffects.Contains(CardId.MulcharmyPurulia)) used++;
            if (used >= 2)
                return false;
            _usedEffects.Add(Card.Id);
            return true;
        }

        private bool HasFollowUpForDroll()
        {
            if (FunctionalBoard() ||
                (Bot.HasInHand(CardId.LevShaddollFusion) && Bot.HasInExtra(CardId.ElShaddollApkallone)) ||
                (Bot.HasInHand(CardId.VoidUnleashing) && VoidCanSearchNow()) ||
                (Bot.HasInHand(CardId.ArmageddonKnight) && Bot.HasInDeck(CardId.ShaddollSquamata) &&
                    Bot.HasInDeck(CardId.TohushaddollGrysta)))
                return true;
            bool fusion = Bot.HasInHandOrInSpellZone(CardId.ShaddollFusion);
            if (fusion && EnemyDeckFusionWindow()) return true;
            if (!fusion && !Bot.HasInHandOrInSpellZone(CardId.ElShaddollFusion)) return false;
            var materials = Bot.Hand.Concat(Bot.GetMonsters()).Where(c => c != Card && c.IsMonster()).ToList();
            return ShaddollFusionIds.Any(id => CanMakeTwoMaterialShaddoll(id, materials));
        }

        private bool DrollActivate()
        {
            if (Duel.Player != 1 || DefaultCheckWhetherCardIsNegated(Card) || !DefaultCheckWhetherBotCanDraw())
                return false;
            // Droll stops both players from drawing. Keep a resolved draw effect while looking for a starter.
            if (_ownDrawOnSummon && Bot.Deck.Count > 3 && !HasFollowUpForDroll())
                return false;
            return !_usedEffects.Contains(CardId.DrollLockBird) && MarkUsed(CardId.DrollLockBird);
        }

        private bool EffectVeilerActivate()
        {
            ClientCard last = Util.GetLastChainCard();
            if (last != null && last.Controller==1 && last.Location==CardLocation.MonsterZone &&
                !CanApplyEffect(last,CardType.Monster,CardId.EffectVeiler,EffectUse.Negate,true)) return false;
            if (CurrentOpponentChainIsCovered() || !DefaultEffectVeiler())
                return false;
            CoverCurrentOpponentChain();
            return true;
        }

        private bool AshBlossomActivate()
        {
            ClientCard last = Util.GetLastChainCard();
            if (last != null && last.Controller==1 && last.Location==CardLocation.MonsterZone &&
                !CanApplyEffect(last,CardType.Monster,CardId.AshBlossomJoyousSpring,EffectUse.Negate,false)) return false;
            if (CurrentOpponentChainIsCovered() || !DefaultAshBlossomAndJoyousSpring())
                return false;
            CoverCurrentOpponentChain();
            return true;
        }

        private void RememberAnsweredOpponentBody()
        {
            ClientCard last = Util.GetLastChainCard();
            if (last != null && last.Controller == 1 && last.Location == CardLocation.MonsterZone)
                _answeredOpponentBodies.Add(last);
        }

        private bool ShekhinagaActivate()
        {
            if (Card.Location == CardLocation.Grave)
                return FusionRecoveryActivate();
            if (DefaultCheckWhetherCardIsNegated(Card) || CurrentOpponentChainIsCovered() || !Bot.Hand.Any(IsShaddollCard))
                return false;
            ClientCard last = Util.GetLastChainCard();
            if (Duel.LastChainPlayer != 1 || last == null || last.IsDisabled() || !MarkUsed(CardId.ElShaddollShekhinaga))
                return false;
            CoverCurrentOpponentChain();
            return true;
        }

        private bool WendikuruhuActivate()
        {
            if (Card.Location == CardLocation.Grave)
            {
                if (!CanUseOrderedGraveTrigger(Card) || !HasRecoverableShaddollCard()) return false;
                if (ReadyForSecondMesh() && SetMonster(CardId.ReeshaddollWendi) &&
                    LiveMonster(CardId.ElShaddollMeshachrer) && LiveMonster(CardId.ShaddollHedgehog) &&
                    RecoverableElFusion())
                    AI.SelectCard(Bot.Graveyard.First(c => c.IsCode(CardId.ElShaddollFusion)));
                return true;
            }
            if (Card.Location != CardLocation.MonsterZone || Card.IsDisabled() || EffectUsed(CardId.ReeshaddollWendikuruhu)) return false;
            if (Duel.CurrentChain.Count == 0 && SettingUpHedgehog() &&
                NextControlAction()?.Action == ControlAction.FlipHedgehog)
                return MarkUsed(CardId.ReeshaddollWendikuruhu);
            bool selfThreat=EnemyThreatens(Card) || DefaultOnBecomeTarget();
            bool usefulFlip=Bot.GetMonsters().Any(c=>c.IsFacedown() && c.HasType(CardType.Flip) &&
                (FlipUpControlScore(c)>0 || (selfThreat && c.IsCode(CardId.TohushaddollGrysta) && HasCopyFuel())));
            if(!usefulFlip) return false;
            if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 0) return false;
            bool enemyWindow = Enemy.GetMonsters().Any(IsWorthWendikuruhuInterruption);
            bool ownReset = Bot.GetMonsters().Any(c => FlipDownControlScore(c) > 0);
            bool develop = Bot.GetMonsters().Any(c => c.IsFacedown() &&
                ((c.IsCode(CardId.NaelshaddollAriel) && HasArielRecovery()) ||
                 (c.IsCode(CardId.TohushaddollGrysta) && BestCopyEffectValue() >= 145) ||
                 (c.IsCode(CardId.ReeshaddollWendi) && Bot.GetMonsterCount() < 5)));
            bool lateWindow = Duel.Phase == DuelPhase.End;
            bool threatened = DefaultOnBecomeTarget() || Bot.GetMonsters().Any(c=>EnemyThreatens(c) &&
                (c.IsFacedown() || c.IsCode(CardId.ElShaddollWinda,CardId.ReeshaddollWendikuruhu,CardId.TohushaddollGrysta)));
            if(selfThreat && usefulFlip)
            {
                if(!MarkUsed(CardId.ReeshaddollWendikuruhu)) return false;
                TraceDecision("CONTROL","Wendikuruhu: resolve useful flip before targeted interruption");
                return true;
            }
            // A newly set Grysta can offer a flip before the next idle
            // menu. Save the once-per-turn flip for Ariel's Squamata return.
            if (!threatened && Duel.Player == 0 && IsMainPhase() && IsLevRouteActive() &&
                !_normalSpent && Enemy.GetFieldCount() == 0 && Bot.GetMonsterCount() < 5 &&
                Bot.HasInHand(CardId.NaelshaddollAriel) && !EffectUsed(CardId.NaelshaddollAriel) &&
                Bot.Banished.Any(c => c.IsCode(CardId.ShaddollSquamata)) && HasArielRecovery())
                return false;
            if (!threatened && !enemyWindow && Duel.Player == 1 && !develop &&
                Bot.GetMonsters().Where(c => c.IsFacedown() && c.HasType(CardType.Flip))
                    .All(c => c.IsCode(CardId.ShaddollSquamata, CardId.ShaddollDragon, CardId.TohushaddollGrysta)))
                return false;
            if(!threatened && CurrentOpponentChainIsCovered()) return false;
            if(!threatened && (Duel.Phase==DuelPhase.Draw || Duel.Phase==DuelPhase.Standby)) return false;
            // Use the repeatable loop on either turn. Preserve reactive flip fuel
            // on their turn until disruption, an endangered body, or a late window.
            bool useful = Duel.Player == 0 ? (develop || CurrentPlan().Goal == RouteGoal.FlipEngine || (enemyWindow && (ownReset || !FunctionalBoard())) || (lateWindow && ownReset)) :
                (enemyWindow || threatened || (lateWindow && (develop || ownReset || Bot.GetMonsters().Any(IsUsefulFacedownFlip))));
            if (!useful) return false;
            if (!threatened && HasLiveEnemyNegate(Card,CardType.Monster,Card.IsSpecialSummoned))
            {
                TraceDecision("HOLD", "Wendikuruhu: live enemy negate; remove or exhaust it before risking the engine");
                return false;
            }
            if (!MarkUsed(CardId.ReeshaddollWendikuruhu)) return false;
            TraceDecision("CONTROL", "Wendikuruhu flip / reset window");
            return true;
        }

        private bool IsWorthWendikuruhuInterruption(ClientCard card)
        {
            if (!CanFlipEnemy(card)) return false;
            bool battleWindow=Duel.Player==1 && (Duel.Phase==DuelPhase.BattleStart ||
                Duel.Phase==DuelPhase.Battle || Enemy.BattlingMonster==card);
            if(battleWindow && card.IsAttack() && card.Attack>0 &&
                (card.Attack>=Bot.LifePoints || Bot.GetMonsters().Any(c=>c.IsFaceup() &&
                    (c.IsCode(CardId.ElShaddollWinda,CardId.ReeshaddollWendikuruhu,CardId.TohushaddollGrysta) ||
                     ControlEngineValue(c)>=140) && card.Attack>=c.GetDefensePower()))) return true;
            if (PendingNegation(card) || card.IsDisabled()) return false;
            if(CriticalBlocker(card)) return true;
            // Turning a monster face-down does not negate an already activated
            // summon trigger, nor prevent its use as ordinary Fusion material.
            if(Duel.CurrentChainInfo.Any(l=>l.ActivatePlayer==1 && l.RelatedCard==card))
                return false; // the current activation will still resolve
            if(_answeredOpponentBodies.Contains(card)) return false;
            // An unused on-field removal can break the lock before battle,
            // even when the summon type was not observed.
            if (Duel.Player == 1 && IsMainPhase() && !_fieldActivations.ContainsKey(card) &&
                (FunctionalWinda() || LiveMonster(CardId.ReeshaddollWendikuruhu)) &&
                (GetOpponentCapabilities(card) & OpponentCapability.Removal) != 0 &&
                Clauses(EffectText(card)).Any(c => c.Contains("target 1 monster your opponent controls") &&
                    !HandCost(c) && !GraveCost(c) && !c.Contains("summoned") && CanPayVisibleCost(card, c)))
                return true;
            // Removing a body from the face-up material pool may matter before battle.
            if (Duel.Player == 1 && IsMainPhase() &&
                card.IsSpecialSummoned &&
                (FunctionalWinda() || Bot.GetMonsters().Any(c => c.IsFacedown() && c.IsCode(CardId.ShaddollSquamata))))
                return true;
            return (GetOpponentCapabilities(card)&(OpponentCapability.Floodgate|OpponentCapability.QuickInteraction))!=0 ||
                (Duel.Player==1 && IsExtraDeckMonster(card));
        }

        private bool SafeSchismMaterial(ClientCard c)
        {
            return c != null && c.IsMonster() &&
                (c.Location == CardLocation.Grave ||
                 (c.Location == CardLocation.MonsterZone && !c.HasType(CardType.Fusion) &&
                  !IsUsefulFacedownFlip(c) && (!c.IsCode(CardId.ArmageddonKnight) || Duel.Player == 1 || _normalSpent) &&
                  (ControlEngineValue(c)<140 || EnemyThreatens(c))));
        }

        // Only public, unresolved links can still be interrupted. A target
        // is the activating object, never another copy with the same ID.
        private bool PendingEnemyLink(int index)
        {
            ChainInfo link = Duel.CurrentChainInfo[index];
            return link.ActivatePlayer == 1 && link.RelatedCard != null &&
                (Duel.SolvingChainIndex == 0 || index + 1 < Duel.SolvingChainIndex) &&
                !Duel.NegatedChainIndexList.Contains(index + 1) &&
                !object.ReferenceEquals(link, _coveredOpponentLink);
        }

        private bool CanNegatePendingMonster(ClientCard card)
        {
            if (card.Location != CardLocation.MonsterZone) return false;
            for (int i = Duel.CurrentChainInfo.Count - 1; i >= 0; --i)
            {
                ChainInfo link = Duel.CurrentChainInfo[i];
                if (link.ActivateLocation == CardLocation.MonsterZone &&
                    object.ReferenceEquals(link.RelatedCard, card) && !_formerFieldLinks.Contains(link) && PendingEnemyLink(i))
                    return true;
            }
            return false;
        }

        private bool PendingSummon(ChainInfo link)
        {
            if (link.ActivateLocation == CardLocation.SpellZone)
            {
                return Clauses(EffectText(link.RelatedCard)).Any(c =>
                    !GraveCost(c) && !c.Contains("if this card is destroyed") &&
                    !c.Contains("when this card is destroyed") &&
                    (c.Contains("fusion summon 1") || c.Contains("special summon 1") ||
                     c.Contains("special summon up to") || c.Contains("special summon it") ||
                     c.Contains("special summon that")));
            }
            if (link.ActivateLocation == CardLocation.MonsterZone)
            {
                // Read the activating slot, not an unrelated summon clause.
                int slot = 0;
                foreach (string clause in Clauses(EffectText(link.RelatedCard)))
                {
                    if (!clause.Contains(":") && !clause.Contains(";")) continue;
                    if (link.ActivateDescription != Util.GetStringId(link.ActivateId, slot++)) continue;
                    if (HandCost(clause) || GraveCost(clause)) return false;
                    string action = clause.Substring(Math.Max(clause.IndexOf(':'), clause.IndexOf(';')) + 1);
                    return action.Contains("special summon 1") || action.Contains("special summon up to") ||
                        action.Contains("fusion summon 1") || action.Contains("special summon it");
                }
                return false;
            }
            if (link.ActivateLocation != CardLocation.Hand) return false;
            // A Main Phase hand starter need not be a Quick Effect. Keep the
            // hand condition and the self-summon in the same public clause.
            return Clauses(EffectText(link.RelatedCard)).Any(c =>
                c.Contains("this card is in your hand") && c.Contains("special summon this card") &&
                !c.Contains("discard this card") && !c.Contains("banish this card"));
        }

        private bool HasPendingEnemySummon()
        {
            for (int i = 0; i < Duel.CurrentChainInfo.Count; ++i)
                if (PendingEnemyLink(i) && PendingSummon(Duel.CurrentChainInfo[i]))
                    return true;
            return false;
        }

        private bool LockBeforePendingSummon()
        {
            if (Duel.Player != 1 || !HasPendingEnemySummon()) return false;
            if (_opponentSpecialSummonsThisTurn == 0) return ShouldEstablishWindaBeforeFirstSummon();
            // A prior summon may already have left the field. Do not pass
            // another summon chain just because the first window was missed.
            return HasPreparedLevControlBoard() && Enemy.GetMonsterCount() == 0 &&
                !FunctionalWinda() && Bot.HasInExtra(CardId.ElShaddollWinda) &&
                HasSchismWindaResources() && !HasUrgentPersistentSpellTrapEngine();
        }

        private bool SchismReady()
        {
            return IsLiveSchism() && !EffectUsed(CardId.ShaddollSchism) &&
                !Duel.CurrentChainInfo.Any(l => l.ActivatePlayer == 0 && l.IsActivateCode(CardId.ShaddollSchism));
        }

        private bool NeedElFusionLock()
        {
            // A face-up Schism can be spent. Do not keep waiting for it
            // after the Flip interruption has also been used. The candidate
            // still has to preserve protected bodies and be legal.
            return Duel.Player == 1 && !FunctionalWinda() && !SchismReady() &&
                EffectUsed(CardId.ReeshaddollWendikuruhu) && HasPendingEnemySummon() &&
                !HasCriticalBlocker() && !WindaBlocksFurtherSummon();
        }

        private int SchismPlanScore(int id)
        {
            if (!Bot.HasInExtra(id)) return -10000;
            NamedCard fusion = NamedCard.Get(id);
            if (fusion == null) return -10000;
            bool liveWinda = FunctionalWinda();
            // Establish the limit before the pending summon, even with a
            // Normal Summoned body already present. Preserve the Flip pair.
            if (id == CardId.ElShaddollWinda && (LockBeforePendingSummon() || RebuildLostLock())) return 9600;
            int removal = Enemy.GetMonsters().Where(e => CanCreditSchismRemoval(e) && (e.Attribute & fusion.Attribute) != 0)
                .Select(e => Math.Max(0, SchismRemovalScore(e))).DefaultIfEmpty(0).Max();
            if (id == CardId.ReeshaddollWendikuruhu && !LiveMonster(id) && Bot.GetMonsters().Any(IsUsefulFacedownFlip)) return 2800 + Math.Min(1000,removal);
            if (id == CardId.ElShaddollWinda && liveWinda && Bot.GetMonsters().Any(c=>c.IsCode(id) && EnemyThreatens(c))) return 4500 + Math.Min(1000,removal);
            if (removal > 0 && Duel.Player == 1 && _opponentSpecialSummonsThisTurn == 1)
                return 6500 + Math.Min(1500, removal);
            // On a developed board, removing an effect monster and keeping
            // a payable negate can stop more than a late summon limit.
            if (id == CardId.ElShaddollShekhinaga && Duel.Player == 1 && _opponentSpecialSummonsThisTurn > 1 &&
                !EffectUsed(id) && Bot.Hand.Any(IsShaddollCard) && Enemy.GetMonsters().Any(e =>
                    e.HasType(CardType.Effect) && (e.Attribute & fusion.Attribute) != 0 && SchismRemovalScore(e) > 0))
                return 5500 + Math.Min(1500, removal);
            if (removal >= 750) return 5500 + Math.Min(1500, removal);
            if (id == CardId.ElShaddollWinda && PreferEarlyWinda())
                return Enemy.GetMonsterCount() == 0 ? 6400 : 5200 + Math.Min(900, removal);
            if (id == CardId.ElShaddollApkallone && BestFutureApkalloneScore() >= 750) return 4800;
            if (id == CardId.ElShaddollWinda && !liveWinda && Duel.Player == 1 && !HasUrgentPersistentSpellTrapEngine())
            {
                return 4000 + Math.Min(900, removal);
            }
            if (removal >= 350) return 2000 + Math.Min(1500, removal);
            return -10000;
        }

        private bool SchismActivate()
        {
            if (DefaultCheckWhetherCardIsNegated(Card) || !IsMainPhase() ||
                HasSafeLethalOnBoard() ||
                (FunctionalWinda() && _specialSummonsThisTurn >= 1)) return false;
            if(Duel.Player==1 && !DefaultOnBecomeTarget() &&
                Duel.CurrentChainInfo.Any(l=>l.ActivatePlayer==1 && DrawsOnSummon(EffectText(l.RelatedCard), CardLocation.Hand | CardLocation.Extra)))
            { TraceDecision("HOLD","Schism: wait for draw-tax chain to resolve"); return false; }
            if(Duel.Player==1 && ShouldStopSpecialSummoning(CardLocation.Extra) &&
                !DefaultOnBecomeTarget() && !HasCriticalBlocker() && Enemy.GetMonsterCount()==0)
            { TraceDecision("HOLD","Schism: no immediate threat under draw tax"); return false; }
            // The server has already put the flipped Trap on our chain
            // when it asks whether to apply its Fusion effect. This is the
            // same link, not a second activation in response to ourselves.
            bool confirming = AI.SelectingEffectYn && Card.IsFaceup() &&
                object.ReferenceEquals(Duel.GetCurrentChainCard(), Card);
            if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 0 && !confirming && !DefaultOnBecomeTarget())
                return false;
            if (Card.IsFacedown() && Duel.Player != 1) return false;
            bool threatened = DefaultOnBecomeTarget();
            bool pendingLock = LockBeforePendingSummon();
            if (!pendingLock && !threatened && !RebuildLostLock() && HasPreparedLevControlBoard() && Enemy.GetMonsterCount() == 0 &&
                Duel.CurrentChain.Count > 0 && !HasUrgentPersistentSpellTrapEngine()) return false;
            if (!pendingLock && !threatened && Duel.Player == 1 && !RebuildLostLock() && (ShouldLeadWithElFusion() ||
                (HasPreparedLevControlBoard() && !ShouldEstablishWindaBeforeFirstSummon() &&
                 !ShouldUseSchismMaterialRemovalWindow() && BestFutureApkalloneScore() < 750))) return false;
            if (EffectUsed(CardId.ShaddollSchism)) return false;
            FusionPlan plan = PlanFusion(CardId.ShaddollSchism);
            if (plan == null || plan.Score < 25) return false;
            TraceDecision("SCHISM", "planned " + plan.Target + " value=" + plan.Score +
                " prompt=" + (AI.SelectingEffectYn ? "effect" : "chain") +
                " pendingSummon=" + LockBeforePendingSummon());
            // Flip activation alone need not consume the once-per-turn Fusion effect.
            return Card.IsFacedown() || MarkUsed(CardId.ShaddollSchism);
        }

        private bool HasStackedEnemySummons()
        {
            // Count separate summon events, never the number of bodies in one
            // effect. Count known summon clauses, excluding GY effects
            // such as a Trap recovery effect or our own Fusion link.
            int summons = 0;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; ++i)
            {
                if (PendingEnemyLink(i) && PendingSummon(Duel.CurrentChainInfo[i]) && ++summons == 2)
                    return true;
            }
            return false;
        }

        private bool ReshActivate()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 0)
                return false;

            bool opponentTurn = Duel.Player == 1;
            bool endWindow = Duel.Phase == DuelPhase.End;
            bool threatenedTrap = EnemyThreatens(Card);
            bool battleEmergency = opponentTurn && Enemy.BattlingMonster != null &&
                (Bot.BattlingMonster == null || Bot.BattlingMonster.IsFacedown());
            if (Card.Location == CardLocation.Grave)
            {
                if (!opponentTurn && LiveLev() && (SettingUpHedgehog() ||
                    SetMonster(CardId.ReeshaddollWendi) && (RecoverWind() || LiveMonster(CardId.ElShaddollShekhinaga))))
                    return false;
                if (opponentTurn && (Duel.Phase == DuelPhase.Draw || Duel.Phase == DuelPhase.Standby) &&
                    LiveMonster(CardId.ElShaddollShekhinaga) && LiveMonster(CardId.ReeshaddollWendikuruhu) &&
                    SetMonster(CardId.ReeshaddollWendi) && Bot.GetMonsterCount() <= 3 &&
                    !EffectUsed(CardId.ReeshaddollWendi) && Bot.HasInDeck(CardId.ShaddollDragon) &&
                    !GraveEngineBlocked() && !WindaBlocksFurtherSummon() &&
                    Bot.Graveyard.Count(c => c.IsCode(CardId.ElShaddollMeshachrer)) >= 2 &&
                    MarkUsed(CardId.ReshShaddollIncarnation))
                {
                    // Pay with the spare EARTH, preserving the DARK for Schism.
                    _pendingReshPayment = true;
                    return true;
                }
                bool hasCost = Bot.Graveyard.Any(c => c != Card && IsShaddollCard(c));
                bool flipNow = Bot.GetMonsters().Any(IsUsefulFacedownFlip);
                bool reset = LiveMonster(CardId.ReeshaddollWendikuruhu) &&
                    Bot.GetMonsters().Any(c => c.IsFaceup() && c.IsCode(CardId.TohushaddollGrysta) && HasCopyFuel()) && !flipNow;
                if (!hasCost || (!flipNow && !reset)) return false;

                // A legal flip is not itself a reason to spend our interruption.
                // Wait for an actual target, threatened flip body, or end phase.
                if (opponentTurn && !endWindow)
                {
                    bool rescueFlip = Bot.GetMonsters().Any(c => IsUsefulFacedownFlip(c) && EnemyThreatens(c));
                    bool liveRemoval = Bot.GetMonsters().Any(c => IsUsefulFacedownFlip(c) &&
                        (c.IsCode(CardId.ShaddollDragon, CardId.ShaddollSquamata) ||
                         (c.IsCode(CardId.TohushaddollGrysta) && Bot.Graveyard.Any(g =>
                            g.IsCode(CardId.ShaddollDragon, CardId.ShaddollSquamata) && CopyEffectValue(g.Id) > 0)))) &&
                        Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(e => e.IsFaceup() &&
                            !PendingRemoval(e) && IsPersistentOpponentThreat(e));
                    if (!rescueFlip && !liveRemoval && !(battleEmergency && flipNow))
                    {
                        TraceDecision("HOLD", "Incarnation GY: wait for a meaningful flip window");
                        return false;
                    }
                }
                return MarkUsed(CardId.ReshShaddollIncarnation);
            }
            if (Card.Location != CardLocation.SpellZone || Bot.GetMonsterCount() >= 5 ||
                WindaBlocksFurtherSummon())
                return false;

            // Revive before either summon resolves. Winda starts counting
            // when face-up, so waiting for the next attack loses this window.
            if (opponentTurn && !FunctionalWinda() && HasStackedEnemySummons())
            {
                ClientCard winda = Bot.Graveyard.FirstOrDefault(c =>
                    c.IsCode(CardId.ElShaddollWinda) && _properlySummonedFusions.Contains(c));
                if (winda != null && MarkUsed(CardId.ReshShaddollIncarnation))
                {
                    // Resh targets before its link appears in CurrentChainInfo.
                    AI.SelectCard(winda);
                    TraceDecision("CONTROL", "Resh: revive Winda before two opposing summon effects resolve");
                    return true;
                }
            }

            // Otherwise keep revival for rescue or the opponent's end phase.
            if (opponentTurn && !endWindow && !threatenedTrap && !battleEmergency)
            {
                TraceDecision("HOLD", "Incarnation trap: preserve revival until threat or end phase");
                return false;
            }
            return Bot.Graveyard.Any(c => IsShaddollMonster(c)) &&
                MarkUsed(CardId.ReshShaddollIncarnation);
        }

        private bool IsImmediateControlNeed(FusionPlan plan)
        {
            if (plan == null) return false;
            if (ThreatenedMaterial(plan)) return true;
            bool missingFlipEngine = !LiveMonster(CardId.ReeshaddollWendikuruhu) && plan.Target == CardId.ReeshaddollWendikuruhu;
            if (missingFlipEngine && (HasGrystaBody() || plan.Materials.Any(c=>c.IsCode(CardId.ReeshaddollWendi) && !EffectUsed(c.Id)))) return true;
            if (plan.Target == CardId.ElShaddollApkallone && BestFutureApkalloneScore() >= 900) return true;
            if (plan.Target == CardId.ElShaddollWinda)
            {
                if (PreferEarlyWinda() && (HasPendingEnemySummon() ||
                    (_elFusionWithoutSchism && _opponentSpecialSummonsThisTurn == 1))) return true;
                if (NeedElFusionLock()) return true;
                if (plan.Materials.Any(c=>c.IsCode(CardId.ElShaddollWinda) && (c.IsDisabled() || EnemyThreatens(c)))) return true;
                if (Duel.Player == 1 && !FunctionalWinda() && !HasControlPiecesToPreserve() &&
                    (_opponentSpecialSummonsThisTurn <= 1 || (!FunctionalBoard() && Enemy.GetMonsters().Any(c=>c.IsFaceup() && !c.IsDisabled() && EffectText(c).Contains("special summon"))))) return true;
            }
            return false;
        }
        private bool ReservedFlipBody(ClientCard c)
        {
            if(c==null || c.Controller!=0 || c.Location!=CardLocation.MonsterZone) return false;
            if(!Bot.GetMonsters().Any(m=>m.IsCode(CardId.ReeshaddollWendikuruhu))) return false;
            return c.IsCode(CardId.ReeshaddollWendikuruhu) ||
                (IsShaddollMonster(c) && c.HasType(CardType.Flip) &&
                 (c.IsFacedown() || c.IsCode(CardId.TohushaddollGrysta) && HasCopyFuel() ||
                  c.IsCode(CardId.NaelshaddollAriel) && HasArielRecovery()));
        }
        private bool ReservedFlipName(int id)
        {
            return Bot.GetMonsters().Any(c=>ReservedFlipBody(c) && c.IsCode(id) &&
                c.IsFacedown() && !EffectUsed(id));
        }
        private bool PendingActualLoss(ClientCard c)
        {
            return c!=null && Duel.CurrentChainInfo.Any(l=>l.ActivatePlayer==1 && l.Targets.Contains(c) &&
                (GetOpponentCapabilities(l.RelatedCard)&OpponentCapability.Removal)!=0 &&
                !TemporaryFieldNegate(l));
        }
        private bool ControlContractAllows(int owner,int id,IList<ClientCard> group)
        {
            if (StopsReflectedLethal(owner, id, group)) return true;
            // The standing objective survives changes of phase, OPT and
            // current targets. An idle flip body is still future interaction.
            if(!Bot.GetMonsters().Any(c=>c.IsCode(CardId.ReeshaddollWendikuruhu))) return true;
            if(owner==CardId.ShaddollSchism && OpensDirectFinish(id,group)) return true;
            if(group.Any(c=>ReservedFlipBody(c) && !PendingActualLoss(c))) return false;
            if(owner!=CardId.ShaddollSchism && owner!=CardId.TohushaddollGrysta &&
                group.Any(c=>c.Location!=CardLocation.Grave && ReservedFlipName(c.Id))) return false;
            if(owner==CardId.ShaddollSchism || owner==CardId.TohushaddollGrysta)
            {
                var fuel=Bot.Graveyard.Where(c=>IsShaddollMonster(c) && c.HasType(CardType.Flip) &&
                    !c.IsCode(CardId.TohushaddollGrysta)).ToList();
                if(HasGrystaBody() && fuel.Count>0 && fuel.All(group.Contains)) return false;
                foreach(int name in new[]{CardId.ShaddollDragon,CardId.ShaddollSquamata})
                    if(HasGrystaBody() && fuel.Any(c=>c.IsCode(name)) &&
                        !fuel.Any(c=>c.IsCode(name) && !group.Contains(c))) return false;
            }
            return true;
        }
        private bool PreserveControlBeforeFusion(int owner, FusionPlan plan, bool trace = true)
        {
            if (plan == null) return false;
            if (StopsReflectedLethal(owner, plan.Target, plan.Materials)) return true;
            if(!ControlContractAllows(owner,plan.Target,plan.Materials))
            {
                if(trace) TraceDecision("HOLD","control contract: preserve reserved Flip bodies and copy fuel");
                return false;
            }
            if(plan.Materials.Any(c=>c.Location==CardLocation.MonsterZone &&
                c.IsCode(CardId.ReeshaddollWendikuruhu) && !c.IsDisabled() &&
                Bot.GetMonsters().Any(m=>m.IsFacedown() && m.HasType(CardType.Flip))) &&
                Duel.CurrentChainInfo.Any(l=>l.ActivatePlayer==1 &&
                    TemporaryFieldNegate(l) && l.Targets.Any(t=>plan.Materials.Contains(t))) &&
                !FusionAnswersBlocker(owner,plan.Target,plan.Materials))
            {
                if(trace) TraceDecision("HOLD","fusion: temporary negate is not removal of recurring engine");
                return false;
            }
            if (!HasControlPiecesToPreserve()) return true;
            bool losesFuel = plan.Materials.Any(c=>c.Location==CardLocation.MonsterZone && !EnemyThreatens(c) &&
                (ControlEngineValue(c)>=140 || IsUsefulFacedownFlip(c)));
            bool urgent = IsImmediateControlNeed(plan);
            // A rescue or a genuinely superior interaction may consume the board. Do not categorically ban materials.
            if (losesFuel && (!urgent || plan.Score < 100))
            {
                if (trace) TraceDecision("HOLD", "fusion " + owner + ": preserve unspent recurring flip resources");
                return false;
            }
            if (plan.Target == CardId.ElShaddollWinda && !urgent && _opponentSpecialSummonsThisTurn > 1)
            {
                if (trace) TraceDecision("HOLD", "fusion " + owner + ": hold for a better Winda window");
                return false;
            }
            return true;
        }
        private bool PreferDeckFusionNow()
        {
            return Duel.Player==0 && IsMainPhase() && Duel.CurrentChain.Count==0 &&
                Bot.HasInHand(CardId.ShaddollFusion) && EnemyDeckFusionWindow() && !WindaBlocksFurtherSummon() &&
                Bot.ExtraDeck.Any(c=>ShaddollFusionIds.Contains(c.Id));
        }

        private bool ElShaddollFusionActivate()
        {
            return CanActivateElShaddollFusionNow();
        }

        private bool ReserveArmageddonStarter()
        {
            return !EffectUsed(CardId.VoidUnleashing) && CurrentPlan().Goal == RouteGoal.Knight &&
                (_planningMenu == null || _planningMenu.SummonableCards.Any(c => c.IsCode(CardId.ArmageddonKnight, CardId.Mathematician)));
        }

        private bool KeepKnightOpening()
        {
            return _planningMenu != null && Duel.Turn == 1 && Duel.Player == 0 && IsMainPhase() && !GraveEngineBlocked() &&
                !ShouldStopSpecialSummoning(CardLocation.Extra) && !Bot.GetMonsters().Any(EnemyThreatens) &&
                ReserveArmageddonStarter();
        }

        private bool CanActivateElShaddollFusionNow()
        {
            // A pending draw-tax effect is not a threat to an existing card.
            // Do not add a summon (especially Winda) ahead of our pending starter
            // just to evade one draw. Re-evaluate after the chain resolves.
            if (Duel.Player == 0 && Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1 &&
                DrawsOnSummon(EffectText(link.RelatedCard), CardLocation.Extra)) &&
                !DefaultOnBecomeTarget() && !Bot.GetMonsters().Any(EnemyThreatens))
            {
                TraceDecision("HOLD", "El Fusion: preserve own combo under pending draw tax");
                return false;
            }
            if (ReserveArmageddonStarter()) return false;
            if (!HasFusionResources(false) || ShouldStopSpecialSummoning(CardLocation.Extra))
                return false;
            if (Duel.Player==0)
            {
                ControlStep step=NextControlAction();
                if (step != null && step.Action == ControlAction.FuseWithMesh && Duel.CurrentChain.Count == 0 &&
                    !HasLiveMeshSearch() && ConversionMaterials(step.Action) != null)
                {
                    _pendingConversion = step.Action;
                    return true;
                }
                if(step!=null && step.Action!=ControlAction.FuseWendikuruhu) return false;
                if(CanCommitControlFusion() && (Duel.CurrentChain.Count==0 || Duel.LastChainPlayer!=0))
                { _goapWendikuruhuCommitted=true; return true; }
            }
            if (MustResolveLevMeshFirst() || MustWaitForLevWendiSearch())
                return false;
            if (Duel.SolvingChainIndex == 0 && Duel.CurrentChain.Count > 0 &&
                Duel.LastChainPlayer == 0)
                return false;
            if (HasSafeLethalOnBoard() || (Duel.Player == 0 && FunctionalWinda() && _specialSummonsThisTurn >= 1))
                return false;
            if (Duel.Player == 1)
            {
                bool schismPriority = ShouldEstablishWindaBeforeFirstSummon() ||
                    ShouldUseSchismMaterialRemovalWindow();
                bool threatened = Card != null &&
                    Card.IsCode(CardId.ElShaddollFusion) && DefaultOnBecomeTarget();
                bool answerPersistentThreat = Bot.HasInExtra(CardId.ElShaddollApkallone) &&
                    BestFutureApkalloneScore() >= 750 &&
                    (!schismPriority || HasUrgentPersistentSpellTrapEngine());
                bool schismAvailable = SchismReady() && !_elFusionWithoutSchism;
                bool mainEnd = AtMainPhaseEnd();
                bool fallbackWindaWindow = !schismAvailable && Enemy.GetMonsterCount() > 0 &&
                    (_opponentSpecialSummonsThisTurn > 0 || mainEnd);
                FusionPlan response = PlanFusion(CardId.ElShaddollFusion);
                bool rescue = ThreatenedMaterial(response);
                bool extension = IsImmediateControlNeed(response) || (response != null &&
                    StopsReflectedLethal(CardId.ElShaddollFusion, response.Target, response.Materials));
                answerPersistentThreat = answerPersistentThreat && response!=null && response.Target==CardId.ElShaddollApkallone;
                fallbackWindaWindow = fallbackWindaWindow && response!=null && response.Target==CardId.ElShaddollWinda;
                return (threatened || rescue || answerPersistentThreat || fallbackWindaWindow || extension) && response != null &&
                    response.Score >= (threatened || rescue ? -100 : 30) && PreserveControlBeforeFusion(CardId.ElShaddollFusion,response);
            }
            if(OpeningWindow() && Duel.CurrentChain.Count==0)
                return CommitOpeningFusion(CardId.ElShaddollFusion);
            bool plannedExtension = HasLevControlExtension() &&
                Bot.HasInMonstersZone(CardId.ElShaddollConstruct) &&
                Bot.HasInExtra(CardId.ReeshaddollWendikuruhu) &&
                !EffectUsed(CardId.ReeshaddollWendi);
            FusionPlan next = PlanFusion(CardId.ElShaddollFusion);
            if (next == null || !PreserveControlBeforeFusion(CardId.ElShaddollFusion,next)) return false;
            bool improve = next.Target == CardId.ReeshaddollWendikuruhu && !LiveMonster(next.Target) ||
                next.Target == CardId.ElShaddollApkallone && Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c=>ApkalloneNegateScore(c)>=750);
            if (FlipEngineLive() && !IsImmediateControlNeed(next) && !DefaultOnBecomeTarget()) return false;
            if (!plannedExtension && !improve && !ThreatenedMaterial(next) && (HasPreparedLevControlBoard() || ControlBoardScore() >= 100)) return false;
            if (next.Score < (plannedExtension ? -100 : 35)) return false;
            return Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2 ||
                Duel.Phase == DuelPhase.BattleStart;
        }

        private bool AtMainPhaseEnd()
        {
            const int timingMainEnd = 0x4;
            return CurrentTiming != -1 && (CurrentTiming & timingMainEnd) != 0;
        }

        private bool FaimenaActivate()
        {
            if (Card.Location != CardLocation.Hand || !IsMainPhase() || HasSafeLethalOnBoard() ||
                (FunctionalWinda() && _specialSummonsThisTurn >= 1) || MustResolveLevMeshFirst() ||
                PreserveConstructExtension() || KeepKnightOpening()) return false;
            if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 0) return false;
            if (Duel.Player==0 && Duel.CurrentChainInfo.Any(link=>link.ActivatePlayer==1 && DrawsOnSummon(EffectText(link.RelatedCard), CardLocation.Hand | CardLocation.Extra)) && !Bot.GetMonsters().Any(EnemyThreatens)) return false;
            if(Duel.Player==0 && Duel.CurrentChain.Count==0 && OpeningWindow())
                return CommitOpeningFusion(CardId.DracotailFaimena);
            FusionPlan plan = PlanFusion(CardId.DracotailFaimena);
            if (plan == null) { TraceDecision("HOLD", "Faimena: no acceptable control-preserving group"); return false; }
            if (!PreserveControlBeforeFusion(CardId.DracotailFaimena,plan)) return false;
            bool response = IsImmediateControlNeed(plan) ||
                StopsReflectedLethal(CardId.DracotailFaimena, plan.Target, plan.Materials);
            bool rescue = ThreatenedMaterial(plan);
            bool refreshWinda = plan.Target==CardId.ElShaddollWinda && plan.Materials.Any(c=>c.IsCode(CardId.ElShaddollWinda) && (c.IsDisabled() || EnemyThreatens(c)));
            // Faimena is legal during either Main Phase. When we have no
            // established interaction, it is also a starter, not only a rescue.
            if (Duel.Player == 0 && !rescue && !refreshWinda)
            {
                if (Duel.CurrentChain.Count != 0 || FunctionalBoard() ||
                    ShouldStopSpecialSummoning(CardLocation.Extra)) return false;
                if (GraveEngineBlocked() &&
                    !FusionAnswersBlocker(CardId.DracotailFaimena,plan.Target,plan.Materials)) return false;
                TraceDecision("PLAN","Faimena starter: "+plan.Target);
                return true;
            }
            // A Main Phase Quick Effect cannot wait for an attack declaration.
            // Only commit the screened Fusion after the opponent requests battle.
            bool needDefender = Duel.Player == 1 && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 &&
                AtMainPhaseEnd() && Duel.CurrentChain.Count == 0 && Bot.GetMonsterCount() == 0 &&
                Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack() && c.Attack > 0);
            if (Duel.Player == 1 && !response && !refreshWinda && !needDefender)
            {
                TraceDecision("HOLD", "Faimena: no urgent response; keep flexible Fusion for later");
                return false;
            }
            if (ShouldStopSpecialSummoning(CardLocation.Extra) && FunctionalBoard() && !rescue) return false;
            return plan.Score >= (rescue ? -100 : Duel.Player==0 ? 85 : 35);
        }

        private bool CartesiaActivate()
        {
            if (Card.Location == CardLocation.Grave)
                return Duel.Phase == DuelPhase.End;
            if (Card.Location != CardLocation.MonsterZone || !IsMainPhase() ||
                ShouldStopSpecialSummoning(CardLocation.Extra) || (FunctionalWinda() && _specialSummonsThisTurn >= 1) || HasSafeLethalOnBoard())
                return false;
            if (MustResolveLevMeshFirst() || PreserveConstructExtension() || KeepKnightOpening())
                return false;
            if (Duel.SolvingChainIndex == 0 && Duel.CurrentChain.Count > 0 &&
                Duel.LastChainPlayer == 0)
                return false;
            if (OpeningWindow() && Duel.CurrentChain.Count == 0 && !InterruptedKnight() && Bot.Deck.Count > 3)
                return CommitOpeningFusion(CardId.BlazingCartesia);
            FusionPlan plan = PlanFusion(CardId.BlazingCartesia);
            return plan != null && plan.Score >= 55 && PreserveControlBeforeFusion(CardId.BlazingCartesia,plan) &&
                (!FlipEngineLive() || IsImmediateControlNeed(plan));
        }

        // A grave activation lock does not prevent searching or fusing from
        // the Deck. Require a real answer and a payable monster reveal.
        private bool TryVoidBreaker()
        {
            EngineBlock blocks = CurrentEngineBlocks();
            if (Duel.Player != 0 || !IsMainPhase() || !EnemyDeckFusionWindow() ||
                (blocks & EngineBlock.GraveEffects) == 0 ||
                (blocks & (EngineBlock.Search | EngineBlock.Summon | EngineBlock.MonsterEffects)) != 0 ||
                WindaBlocksFurtherSummon() || !DefaultCheckWhetherBotCanSearch() ||
                !Bot.HasInExtra(CardId.ElShaddollApkallone) || EffectUsed(CardId.ElShaddollApkallone + 1) ||
                EffectUsed(CardId.ShaddollFusion) || Bot.HasInHand(CardId.ShaddollFusion) ||
                !Bot.HasInDeck(CardId.ShaddollFusion) ||
                !Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c => CriticalBlocker(c) &&
                    CanApplyEffect(c, CardType.Monster, CardId.ElShaddollApkallone, EffectUse.Negate, true)))
                return false;

            var materials = ShaddollMainMonsterIds.Where(Bot.HasInDeck).ToList();
            if (!materials.Any(a => materials.Any(b => OpeningLegal(CardId.ElShaddollApkallone, a, b))))
                return false;
            var reveal = Bot.Hand.FirstOrDefault(c => c != Card && IsShaddollMonster(c));
            int trap = Bot.HasInDeck(CardId.ShaddollSchism) ? CardId.ShaddollSchism : CardId.ReshShaddollIncarnation;
            if (reveal == null || !Bot.HasInDeck(trap) || !MarkUsed(CardId.VoidUnleashing)) return false;
            var cost = Bot.Hand.Where(c => c != Card && !c.IsCode(CardId.ShaddollFusion, CardId.ShaddollSchism))
                .OrderByDescending(VoidDiscardScore).FirstOrDefault() ?? reveal;
            _goapVoidStep = new ControlStep { Action = ControlAction.VoidSearch,
                A = reveal.Id, B = CardId.ShaddollFusion, C = trap, D = cost.Id };
            _voidOriginalType = _voidRevealedType = CardType.Monster;
            AI.SelectCard(reveal);
            TraceDecision("BREAK", "Void -> Shaddoll Fusion + trap; recheck deck access and Apkallone at resolution");
            return true;
        }

        private bool VoidUnleashingActivate()
        {
            if (Card.Location == CardLocation.Grave)
            {
                // Infernoid Evil returns to the Extra Deck on the resolving add-to-hand prompt.
                if (DefaultCheckWhetherCardIsNegated(Card) || !Bot.Graveyard.Any(c=>c.IsCode(CardId.InfernoidEvil)) ||
                    !MarkUsed(CardId.VoidUnleashing + 1)) return false;
                TraceDecision("RECYCLE", "Void returns Infernoid Evil for future Lev");
                return true;
            }
            if (!DefaultCheckWhetherBotCanSearch() || DefaultCheckWhetherCardIsNegated(Card) || HasSafeLethalOnBoard())
                return false;
            if (GraveEngineBlocked())
            {
                if (TryVoidBreaker()) return true;
                TraceDecision("HOLD", "Void: no verified deck Fusion answer under grave lock");
                return false;
            }
            // Revealing a Spell cannot fetch Lev. With Knight available
            // save Void for the Wendi reveal after the Mesh search.
            if (KeepKnightOpening() && !Bot.Hand.Any(c => c != Card && IsShaddollCard(c) &&
                (c.IsMonster() || c.IsTrap()) && HasVoidPair(GetBaseType(c)))) return false;
            ControlStep step=NextControlAction();
            if (step != null && step.Action != ControlAction.VoidSearch &&
                !(step.Action == ControlAction.TributeMesh && _levMeshSearchResolved &&
                  Bot.HasInHand(CardId.ReeshaddollWendi) && VoidCanSearchNow()))
                return false;
            _goapVoidStep=null;
            if (MustWaitForLevWendiSearch()) return false;
            if (Duel.Player == 0 && IsLevRouteActive() &&
                Bot.GetMonsters().Any(c => c.IsCode(CardId.ElShaddollMeshachrer) &&
                    c.IsFaceup() && !c.IsDisabled()) &&
                !_levMeshSearchResolved && HasLiveMeshSearch() &&
                (_planningMenu == null || HasControlOffer(_planningMenu, ControlAction.MeshSearch)))
                return false;
            if(step!=null && step.Action==ControlAction.VoidSearch)
            {
                ClientCard planned=Bot.Hand.FirstOrDefault(c=>c!=Card && c.IsCode(step.A) && HasVoidPair(GetBaseType(c)));
                if(planned!=null && MarkUsed(CardId.VoidUnleashing))
                {
                    _goapVoidStep = step;
                    _voidOriginalType = _voidRevealedType = GetBaseType(planned);
                    AI.SelectCard(planned); return true;
                }
                return false;
            }
            ClientCard reveal = Bot.Hand
                .Where(c => c != Card && IsShaddollCard(c) && HasVoidPair(GetBaseType(c)))
                .OrderBy(c => IsLevRouteActive() && c.IsCode(CardId.ReeshaddollWendi) ? -1 :
                    c.IsMonster() ? 0 : c.IsTrap() ? 1 : 2)
                .ThenByDescending(ShaddollMonsterSearchScore)
                .FirstOrDefault();
            if (reveal == null)
                return false;
            if (!MarkUsed(CardId.VoidUnleashing)) return false;
            _voidOriginalType = _voidRevealedType = GetBaseType(reveal);
            AI.SelectCard(reveal);
            return true;
        }

        private bool LevPrimaryActivate()
        {
            if (_incompatibleExtraSummoned) return false;
            if(GraveEngineBlocked()) { TraceDecision("HOLD","Lev: Extra Deck dump cannot produce GY value"); return false; }
            if (ReserveArmageddonStarter()) return false;
            if (DefaultCheckWhetherCardIsNegated(Card) || HasSafeLethalOnBoard())
                return false;
            if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
                return false;
            if (Bot.GetSpells().Any(c => c != Card && c.IsCode(CardId.LevShaddollFusion) &&
                c.IsFaceup() && !c.IsDisabled())) return false;
            if (Bot.ExtraDeck.Count == 0)
                return false;
            if(Duel.Player==0 && LiveMonster(CardId.ElShaddollMeshachrer))
            {
                var step=NextControlAction();
                if(step!=null && step.Action!=ControlAction.ActivateLev) return false;
                _goapLevDumpEvil=step!=null && !Bot.HasInHand(CardId.VoidUnleashing) &&
                    Bot.HasInExtra(CardId.InfernoidEvil) && Bot.HasInDeck(CardId.VoidUnleashing);
            }
            if (CurrentPlan().Goal == RouteGoal.Hold && FunctionalBoard() && !HasRecoverableShaddollCard() &&
                !Bot.HasInExtra(CardId.ElShaddollApkallone) && !Bot.HasInExtra(CardId.InfernoidEvil)) return false;
            if (!MarkUsed(CardId.LevShaddollFusion)) return false;
            _shaddollExtraDeckLock = true;
            _levDumpObserved = false;
            return true;
        }

        private bool RecoverableElFusion()
        {
            return Bot.Graveyard.Any(c => c.IsCode(CardId.ElShaddollFusion));
        }

        private bool LevTributeActivate()
        {
            if (_incompatibleExtraSummoned) return false;
            if (Card.Location != CardLocation.SpellZone || !Card.IsFaceup() || EffectUsed(CardId.LevShaddollFusion + 1) ||
                DefaultCheckWhetherCardIsNegated(Card) || HasSafeLethalOnBoard())
                return false;
            if(Duel.Player==0 && LiveMonster(CardId.ElShaddollMeshachrer))
            {
                ControlStep step=NextControlAction();
                if(step!=null)
                {
                    if(step.Action!=ControlAction.TributeMesh) return false;
                    ClientCard mesh=Bot.GetMonsters().FirstOrDefault(c=>c.IsCode(CardId.ElShaddollMeshachrer) && c.IsFaceup());
                    if(mesh!=null && MarkUsed(CardId.LevShaddollFusion+1))
                    {
                        _goapConstructCommitted=true; _levTributedMesh=true; _shaddollExtraDeckLock=true;
                        AI.SelectCard(mesh); return true;
                    }
                    return false;
                }
            }
            ClientCard recycle = Bot.GetMonsters().FirstOrDefault(c=>c.IsCode(CardId.ReeshaddollWendikuruhu) && c.IsFaceup());
            if (recycle != null && ReadyForSecondMesh() && RecoverableElFusion() &&
                NextControlAction()?.Action == ControlAction.TributeWind && MarkUsed(CardId.LevShaddollFusion + 1))
            {
                _pendingConversion = ControlAction.TributeWind;
                _shaddollExtraDeckLock = true;
                AI.SelectCard(recycle);
                return true;
            }
            bool recoverSchism = Bot.Graveyard.Any(c=>c.IsCode(CardId.ShaddollSchism)) && !Bot.HasInHandOrInSpellZone(CardId.ShaddollSchism);
            bool meshTrade = Duel.Player==0 && Duel.Phase==DuelPhase.Main1 && Bot.GetMonsters().Any(c=>c.IsCode(CardId.ElShaddollMeshachrer) && c.IsFaceup() && c.IsAttack() &&
                Enemy.GetMonsters().Any(e=>e.IsFaceup() && e.IsAttack() && e.Attack==c.Attack && e.Attack>0 && !ReflectedBattle(e) && !HasBattleImmunity(e)));
            bool reshRecovery = Bot.HasInSpellZone(CardId.ReshShaddollIncarnation) && !EffectUsed(CardId.ReshShaddollIncarnation);
            if (recycle != null && EffectUsed(CardId.ReeshaddollWendikuruhu) && recoverSchism && Bot.HasInExtra(CardId.ElShaddollConstruct) &&
                (meshTrade || reshRecovery) && !ShouldStopSpecialSummoning(CardLocation.Extra) && !FunctionalWinda() &&
                MarkUsed(CardId.LevShaddollFusion + 1))
            {
                AI.SelectCard(recycle);
                _levRecycledWendikuruhu = true; _shaddollExtraDeckLock = true;
                TraceDecision("RECYCLE", "Lev converts used Wendikuruhu; Schism recovery with revival path");
                return true;
            }
            ClientCard tribute = Bot.GetMonsters()
                .Where(c => c.HasType(CardType.Fusion) && c.IsFaceup() && !ShouldPreserveMonster(c))
                .Where(c => !c.IsCode(CardId.ElShaddollConstruct) || c.IsDisabled() ||
                    !Enemy.GetMonsters().Any(e => e.IsFaceup() && IsExtraDeckMonster(e)))
                .OrderByDescending(c => c.IsCode(CardId.ElShaddollMeshachrer) && IsLevRouteActive() ? 1 : 0)
                .ThenBy(c => LevTributeScore(c))
                .FirstOrDefault();
            bool finishCommittedRoute = tribute != null &&
                tribute.IsCode(CardId.ElShaddollMeshachrer) && IsLevRouteActive() &&
                ControlBoardScore() < 100;
            // Mesh has usually spent its search before this offer and supplies
            // no interruption by itself. Once Lev can legally convert it, one
            // additional draw under Maxx C/Fuwalos is preferable to ending on
            // the exact exposed body observed in the broad-run losses.
            if (tribute == null ||
                (!finishCommittedRoute && FunctionalBoard() && !tribute.IsDisabled()) ||
                (ShouldStopSpecialSummoning(CardLocation.Extra) && !finishCommittedRoute) ||
                !MarkUsed(CardId.LevShaddollFusion + 1))
                return false;
            AI.SelectCard(tribute);
            _levTributedMesh = tribute.IsCode(CardId.ElShaddollMeshachrer);
            _levTributedApkallone = tribute.IsCode(CardId.ElShaddollApkallone) ? tribute : null;
            _shaddollExtraDeckLock = true;
            return true;
        }

        private bool InterruptedKnight()
        {
            return Duel.Player == 0 && _normalSpent && _armageddonRouteStarted && !_armageddonMeshSummoned &&
                !(Bot.HasInMonstersZone(CardId.ArmageddonKnight) || Bot.HasInMonstersZone(CardId.Mathematician)) && !FunctionalBoard() &&
                Bot.GetMonsters().Any(c => c.IsFacedown() && IsShaddollMonster(c));
        }

        private bool FusionDeploymentActivate()
        {
            if (DefaultCheckWhetherCardIsNegated(Card) || KeepKnightOpening() ||
                ShouldStopSpecialSummoning(CardLocation.Deck) || HasSafeLethalOnBoard())
                return false;
            return Bot.HasInDeck(CardId.BlazingCartesia) && Bot.HasInExtra(CardId.GranguignolDuskDragon);
        }

        private bool ShaddollDeckFusionActivate()
        {
            return EnemyDeckFusionWindow() && ShaddollFusionActivate();
        }

        private bool ShaddollFusionActivate()
        {
            if (Duel.Player != 0 || !IsMainPhase() ||
                DefaultCheckWhetherCardIsNegated(Card) || HasSafeLethalOnBoard())
                return false;
            // The engine offers this activation only when a legal fusion exists.
            // Extra Deck type is a heuristic, not proof of its summon provenance.
            bool deckMaterialWindow = EnemyDeckFusionWindow();
            if (PreferDeckFusionNow()) TraceDecision("PLAN", "deck Fusion available before consuming hand/field engine");
            if (!deckMaterialWindow)
            {
                var advance = NextControlAction();
                if (advance != null)
                {
                    if (advance.Action != ControlAction.FuseShekhinaga || ConversionMaterials(advance.Action) == null ||
                        !MarkUsed(CardId.ShaddollFusion)) return false;
                    _pendingConversion = advance.Action;
                    return true;
                }
            }
            bool recovery = !Bot.GetMonsters().Any(c => c.IsFaceup() && c.IsMonster()) && deckMaterialWindow;
            if (recovery) return MarkUsed(CardId.ShaddollFusion);
            if (ReserveArmageddonStarter()) return false;
            if ((!deckMaterialWindow && !HasFusionResources(false)) ||
                ShouldStopSpecialSummoning(CardLocation.Extra) ||
                (FunctionalWinda() && _specialSummonsThisTurn >= 1) ||
                (ControlBoardScore() >= 140 && FunctionalBoard() && !deckMaterialWindow))
                return false;
            if (EffectUsed(CardId.ShaddollFusion)) return false;
            if (!deckMaterialWindow && InterruptedKnight() && WorthFusion(CardId.ShaddollFusion))
                return MarkUsed(CardId.ShaddollFusion);
            if (!deckMaterialWindow && OpeningWindow() && Duel.CurrentChain.Count == 0)
                return CommitOpeningFusion(CardId.ShaddollFusion) && MarkUsed(CardId.ShaddollFusion);
            if (!deckMaterialWindow && !WorthFusion(CardId.ShaddollFusion,25)) return false;
            return MarkUsed(CardId.ShaddollFusion);
        }

        private bool ScheirenActivate()
        {
            if (Card.Location == CardLocation.Hand)
            {
                if (KeepKnightOpening() || GraveEngineBlocked() || FunctionalWinda() || ShouldStopSpecialSummoning(CardLocation.Hand) ||
                    HasSafeLethalOnBoard() || Bot.GetMonsterCount() >= 5 ||
                    Bot.Deck.Count <= 3 ||
                    !Bot.Hand.Any(c => c != Card && (IsShaddollMonster(c) ||
                        (c.IsMonster() && ExposedToLethal()))))
                    return false;
                if (FlipEngineLive() && !HasCriticalBlocker()) return false;
                var plan = _planningMenu == null ? null : FindOpeningPlan();
                if (plan != null && plan.FirstOwner != CardId.TearlamentsScheiren &&
                    plan.FirstOwner != -1 && !plan.AwaitMill) return false;
                if (!MarkUsed(CardId.TearlamentsScheiren)) return false;
                _scheirenSource = Card;
                _scheirenSend = plan != null && plan.FirstOwner == Card.Id ? plan.FirstTarget : 0;
                TraceDecision("GUIDE", "Scheiren send=" + _scheirenSend + " -> observe mill before choosing triggers");
                return true;
            }
            if (Card.Location == CardLocation.Grave)
            {
                // Void can send Scheiren while Mesh is waiting to be tributed.
                // Winda would lock out the rest of the Lev line, even if the
                // material chooser could spare Mesh itself.
                return !MustResolveLevMeshFirst() && !PreserveConstructExtension() && CanUseOrderedGraveTrigger(Card) &&
                    !FunctionalWinda() && !ShouldStopSpecialSummoning(CardLocation.Extra) &&
                    Bot.HasInExtra(CardId.ElShaddollWinda) && Card.HasAttribute(CardAttribute.Dark) &&
                    Bot.Hand.Concat(Bot.GetMonsters()).Concat(Bot.Graveyard)
                        .Any(c => c != Card && IsShaddollMonster(c)) &&
                    MarkUsed(CardId.TearlamentsScheiren + 1);
            }
            return false;
        }

        private bool ArmageddonKnightSummon()
        {
            if (!IsMainPhase() || Bot.GetMonsterCount() >= 5 || _normalSpent || HasSafeLethalOnBoard()) return false;
            if(FlipEngineLive() && Bot.GetMonsterCount()>=4 && Bot.HasInHandOrInSpellZone(CardId.ShaddollSchism) &&
                !(Bot.HasInDeck(CardId.ShaddollDragon) && !EffectUsed(CardId.ShaddollDragon) && HasUrgentPersistentSpellTrapEngine()))
            { TraceDecision("HOLD","Knight: reserve space for Schism"); return false; }
            if(GraveEngineBlocked()) return false;
            if (!Bot.HasInDeck(CardId.ShaddollSquamata) && !HasShaddollSendTarget()) return false;
            _normalSpent = true;
            TraceDecision("SUMMON", Card.Id + " -> evaluate next action after resolution");
            return true;
        }

        private bool MathematicianActivate()
        {
            if (Card.Location == CardLocation.Grave)
                return (ActivateDescription <= 0 || ActivateDescription == Util.GetStringId(Card.Id, 1)) &&
                    DefaultCheckWhetherBotCanDraw() && Bot.Deck.Count > 1 && !DefaultCheckWhetherCardIsNegated(Card);
            return Card.Location == CardLocation.MonsterZone &&
                (ActivateDescription <= 0 || ActivateDescription == Util.GetStringId(Card.Id, 0)) &&
                !DefaultCheckWhetherCardIsNegated(Card) && !GraveEngineBlocked() &&
                ShaddollMainMonsterIds.Any(id => Bot.HasInDeck(id) && SourceLevel(id) <= 4 && !EffectUsed(id));
        }

        private bool ArmageddonKnightActivate()
        {
            return Card.Location == CardLocation.MonsterZone && !GraveEngineBlocked() && HasShaddollSendTarget();
        }

        private bool SquamataActivate()
        {
            if (Card.Location == CardLocation.MonsterZone)
            {
                if (!Enemy.GetMonsters().Any(c=>!PendingRemoval(c) && CanApplyEffect(c,CardType.Monster,CardId.ShaddollSquamata,EffectUse.Destroy,true)) || !MarkUsed(CardId.ShaddollSquamata)) return false;
                _queuedTargetOwner = CardId.ShaddollSquamata;
                return true;
            }
            return !ReservedFlipName(CardId.ShaddollSquamata) && !GraveEngineBlocked() && CanUseOrderedGraveTrigger(Card) &&
                HasShaddollSendTarget() && MarkUsed(CardId.ShaddollSquamata);
        }

        private bool HedgehogActivate()
        {
            if (Bot.Deck.Count <= 1 || !DefaultCheckWhetherBotCanSearch() || DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return ShaddollSpellTrapIds.Any(Bot.HasInDeck) && MarkUsed(CardId.ShaddollHedgehog);
            return CanUseOrderedGraveTrigger(Card) &&
                ShaddollMainMonsterIds.Any(Bot.HasInDeck) && MarkUsed(CardId.ShaddollHedgehog);
        }

        private bool CanSetFromWendi()
        {
            return !EffectUsed(CardId.ReeshaddollWendi) && !WindaBlocksFurtherSummon() &&
                Bot.GetMonsterCount() < 5 && ShaddollMainMonsterIds.Any(id =>
                    id != CardId.ReeshaddollWendi && Bot.HasInDeck(id));
        }

        private bool WendiActivate()
        {
            return (Card.Location != CardLocation.Grave || CanUseOrderedGraveTrigger(Card)) &&
                Bot.GetMonsterCount() < 5 && ShaddollMainMonsterIds.Any(Bot.HasInDeck) &&
                MarkUsed(CardId.ReeshaddollWendi);
        }

        private bool DragonActivate()
        {
            bool useful = Card.Location == CardLocation.MonsterZone ?
                Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c => !PendingRemoval(c) && CanApplyEffect(c,CardType.Monster,CardId.ShaddollDragon,EffectUse.Bounce,true)) :
                Enemy.GetSpells().Any(c => !PendingRemoval(c) && CanApplyEffect(c,CardType.Monster,CardId.ShaddollDragon,EffectUse.Destroy,true));
            if (!(Card.Location != CardLocation.Grave || CanUseOrderedGraveTrigger(Card)) || !useful || !MarkUsed(CardId.ShaddollDragon)) return false;
            _dragonDestroyMode = Card.Location == CardLocation.Grave;
            _queuedTargetOwner = CardId.ShaddollDragon;
            return true;
        }

        private bool BeastActivate()
        {
            // Beast draws first, so an empty hand still supplies the subsequent discard.
            int draws = Card.Location == CardLocation.MonsterZone ? 2 : 1;
            return Bot.Deck.Count > draws && DefaultCheckWhetherBotCanDraw() && !DefaultCheckWhetherCardIsNegated(Card) &&
                (Card.Location != CardLocation.Grave || CanUseOrderedGraveTrigger(Card)) && MarkUsed(CardId.ShaddollBeast);
        }

        private bool ArielActivate()
        {
            bool useful = Card.Location == CardLocation.MonsterZone ?
                HasArielRecovery() : UsefulEnemyGrave();
            return (Card.Location != CardLocation.Grave || CanUseOrderedGraveTrigger(Card)) &&
                useful && MarkUsed(CardId.NaelshaddollAriel);
        }

        private bool TohushaddollGrystaActivate()
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;
            if (Card.Location == CardLocation.MonsterZone)
            {
                if (BestCopyEffectValue() <= 0 || !MarkUsed(CardId.TohushaddollGrysta))
                    return false;
                _grystaCopyId = 0;
                _queuedTargetOwner = CardId.TohushaddollGrysta;
                return true;
            }
            if (_incompatibleExtraSummoned) return false;
            if(ReservedFlipName(CardId.TohushaddollGrysta))
            { TraceDecision("HOLD","Grysta GY: reserve shared OPT for field copy"); return false; }
            if (!CanUseOrderedGraveTrigger(Card) || FunctionalWinda() ||
                ShouldStopSpecialSummoning(CardLocation.Extra) || !HasFusionResources(true))
                return false;
            bool committed = CanCommitArmageddonMesh() || HasGraveMeshMaterials(false) ||
                (IsLevRouteActive() && _levRouteStage < LevRouteStage.MeshachrerSummoned);
            if (!committed && !WorthFusion(CardId.TohushaddollGrysta, FunctionalBoard() ? 170 : 45)) return false;
            if (!MarkUsed(CardId.TohushaddollGrysta))
                return false;
            _shaddollExtraDeckLock = true;
            return true;
        }

        private bool ConstructActivate()
        {
            if (Card.Location == CardLocation.MonsterZone)
            {
                if(GraveEngineBlocked()) { TraceDecision("HOLD","Construct: grave outcome blocked"); return false; }
                return HasShaddollSendTarget();
            }
            return CanUseOrderedGraveTrigger(Card) && HasRecoverableSpellTrap();
        }

        private bool ApkalloneActivate()
        {
            if (Card.Location == CardLocation.MonsterZone)
            {
                if (Card.IsDisabled() || EffectUsed(CardId.ElShaddollApkallone + 1) || !Enemy.GetMonsters().Concat(Enemy.GetSpells())
                    .Any(c=>c.IsFaceup() && !c.IsDisabled() && ApkalloneNegateScore(c)>0) || !MarkUsed(CardId.ElShaddollApkallone+1)) return false;
                _queuedTargetOwner = CardId.ElShaddollApkallone;
                return true;
            }
            return CanUseOrderedGraveTrigger(Card) && HasRecoverableShaddollCard() && MarkUsed(CardId.ElShaddollApkallone);
        }

        private bool InfernoidEvilActivate()
        {
            return (Card.Location == CardLocation.Grave || Card.Location == CardLocation.Removed) &&
                (Card.Location != CardLocation.Grave || CanUseOrderedGraveTrigger(Card)) &&
                DefaultCheckWhetherBotCanSearch() && Bot.HasInDeck(CardId.VoidUnleashing) && VoidHasPotentialPair();
        }

        private bool MeshachrerActivate()
        {
            if (Card.Location == CardLocation.MonsterZone)
            {
                // The Lua script uses SetCountLimit(1) without a shared card
                // code: each properly summoned copy owns its own search.
                if (Bot.Deck.Count <= 1 || _usedMeshSearches.Contains(Card) ||
                    !DefaultCheckWhetherBotCanSearch() || DefaultCheckWhetherCardIsNegated(Card) ||
                    !CanAffordMeshSearch() || !HasUsefulMeshSearch())
                    return false;
                _usedMeshSearches.Add(Card);
                return true;
            }
            // Meshachrer's Graveyard revival has no count limit in the selected
            // script. Do not turn it into a fabricated hard once-per-turn.
            return Card.Location == CardLocation.Grave && CanUseOrderedGraveTrigger(Card) &&
                Bot.GetMonsterCount() < 5 && Bot.Graveyard.Any(c => c != Card && IsShaddollMonster(c) &&
                    (!c.HasType(CardType.Fusion) || _properlySummonedFusions.Contains(c)) &&
                    (!c.IsCode(CardId.ShaddollHedgehog) || !_waitingForLevWendi));
        }

        private bool FusionRecoveryActivate()
        {
            return Card.Location == CardLocation.Grave &&
                CanUseOrderedGraveTrigger(Card) && HasRecoverableSpellTrap();
        }

        private bool PerfumeDancerActivate()
        {
            return Card.Location == CardLocation.Grave && CanWinBattleWithPerfume();
        }

        private bool CanWinBattleWithPerfume()
        {
            if (Duel.Player != 0 || Duel.Turn <= 1 || Duel.Phase > DuelPhase.Battle) return false;
            return Enemy.GetMonsters().Any(enemy => enemy.IsFaceup() && enemy.IsAttack() && enemy.BaseDefense > 0 &&
                !IsBattleObstacle(enemy) && Bot.GetMonsters().Any(attacker => attacker.IsFaceup() && attacker.IsAttack() &&
                    attacker.Attack > 0 && !attacker.Attacked && attacker.Attack <= enemy.Attack &&
                    (attacker.Attack < enemy.Attack || !CanStartLevPrimaryRoute() ||
                     attacker.Attack - Math.Max(0, enemy.Attack - enemy.BaseDefense) >= Enemy.LifePoints) &&
                    attacker.Attack > Math.Max(0, enemy.Attack - enemy.BaseDefense)));
        }

        private bool GranguignolActivate()
        {
            if (Card.Location == CardLocation.MonsterZone)
                return !GraveEngineBlocked() && Bot.ExtraDeck.Any(c => c.Level >= 6 && c.HasAttribute(CardAttribute.Light | CardAttribute.Dark));
            return false; // No Dogmatika or Despia summon target exists in the supplied deck.
        }

        private bool CartesiaSummon()
        {
            if (Duel.Player != 0 || !IsMainPhase() || _normalSpent || Bot.GetMonsterCount() >= 5 ||
                ReserveArmageddonStarter() || HasSafeLethalOnBoard()) return false;
            FusionPlan plan = PlanFusion(CardId.BlazingCartesia);
            bool canClear = plan != null && plan.Score >= (Bot.Deck.Count <= 3 ? 55 : 90) && !FunctionalBoard();
            bool canPressure = Duel.Phase == DuelPhase.Main1 && Enemy.GetMonsterCount()==0 && Enemy.LifePoints <= 1500;
            if (!canClear && !canPressure) return false;
            _normalSpent = true;
            TraceDecision("SUMMON", "Cartesia for available extension or safe pressure");
            return true;
        }
        private bool AlreadySetFlip()
        {
            return Card != null && Card.HasType(CardType.Flip) &&
                Bot.GetMonsters().Any(c => c.IsFacedown() && c.IsCode(Card.Id) && !EnemyThreatens(c));
        }

        private bool SetArielForLev()
        {
            if (_normalSpent || AlreadySetFlip() || !IsLevRouteActive() || !LiveMonster(CardId.ElShaddollConstruct) ||
                !HasLevControlExtension() || !Bot.HasInHand(CardId.ReeshaddollWendi) ||
                !Bot.Banished.Any(c => c.IsCode(CardId.ShaddollSquamata)) ||
                Bot.GetMonsterCount() > 2 || !ControlRouteWindow()) return false;
            _normalSpent = true;
            return true;
        }

        private bool SetShaddollMonster()
        {
            if (Bot.GetMonsterCount() >= 5 || _normalSpent || Card == null || Card.Level > 4 || Card.IsCode(CardId.ShaddollBeast, CardId.TohushaddollGrysta) || HasSafeLethalOnBoard()) return false;
            if (AlreadySetFlip()) return false;
            if (ReserveArmageddonStarter() || ReservedForRoute(Card)) return false;
            if(OpeningWindow() && Duel.CurrentChain.Count==0)
            {
                var p=FindOpeningPlan();
                if(p!=null)
                {
                    if(p.FirstOwner!=-1 || p.FirstTarget!=Card.Id)return false;
                    _normalSpent=true;return true;
                }
            }
            // An already spent Lev can stay face-up for many turns. Winda
            // alone cannot remove a bigger body. Prepare a Normal Set now.
            bool useful = LiveMonster(CardId.ReeshaddollWendikuruhu) || !HasImmediateFusionStarter() ||
                Bot.GetMonsterCount() == 0 || CanBreakWindaStall(Card);
            if (useful) _normalSpent = true;
            return useful;
        }

        private bool SetSpellTrap()
        {
            // A newly set trap cannot chain to an available back-row wipe.
            if (Card.IsCode(CardId.ReshShaddollIncarnation) && Enemy.GetMonsters().Any(c =>
                c.IsFaceup() && !c.IsDisabled() && !_resolvedFieldEffects.Contains(c) &&
                Clauses(EffectText(c)).Any(t => t.Contains("quick effect") && !HandCost(t) &&
                    !GraveCost(t) && t.Contains("destroy all spells/traps"))))
            {
                TraceDecision("HOLD", "Resh: live back-row removal");
                return false;
            }

            // Finish the Lev line in the recorded order even when Schism
            // appears first in the menu. Never wait for an unavailable set.
            if (Card.IsCode(CardId.ShaddollSchism) && _levRouteStage == LevRouteStage.ControlShellPrepared &&
                Bot.GetSpellCountWithoutField() < 3 && Duel.MainPhase != null &&
                Duel.MainPhase.SpellSetableCards.Any(c => c.IsCode(CardId.ElShaddollFusion)))
                return false;
            if (Card.IsCode(CardId.ShaddollSchism, CardId.ElShaddollFusion))
                return Bot.GetSpellCountWithoutField() < 4;
            return DefaultSpellSet();
        }

        private bool CanBreakWindaStall(ClientCard flip)
        {
            if (!FunctionalWinda() || LiveMonster(CardId.ReeshaddollWendikuruhu) ||
                !flip.IsCode(CardId.ShaddollDragon, CardId.ShaddollSquamata) ||
                flip.Location == CardLocation.Hand && Bot.GetMonsters().Any(c => c != flip && c.IsFacedown() &&
                    c.IsCode(CardId.ShaddollDragon, CardId.ShaddollSquamata))) return false;
            var use = flip.IsCode(CardId.ShaddollDragon) ? EffectUse.Bounce : EffectUse.Destroy;
            return Enemy.GetMonsters().Any(c => c.IsFaceup() && !PendingRemoval(c) &&
                (c.GetDefensePower() >= 2200 || CriticalBlocker(c)) &&
                CanApplyEffect(c, CardType.Monster, flip.Id, use, true));
        }

        private bool ExposedToLethal()
        {
            return Duel.Player == 0 && IsMainPhase() && Bot.GetMonsterCount() == 0 &&
                Enemy.GetMonsters().Where(c => c.IsFaceup() && c.IsAttack()).Sum(c => Math.Max(0, c.Attack)) >= Bot.LifePoints;
        }

        private bool EmergencySet()
        {
            if (_normalSpent || Duel.Player != 0 || !IsMainPhase() || Duel.MainPhase == null ||
                Bot.GetMonsterCount() != 0) return false;
            int damage = Enemy.GetMonsters().Where(c => c.IsFaceup() && c.IsAttack()).Sum(c => Math.Max(0, c.Attack));
            if (damage <= 0) return false;
            // Leave room for one additional small attacker. With a wider
            // margin, only spend a duplicate blocker against a large attacker.
            bool close = Bot.LifePoints - damage <= 1600;
            if (!close && damage < 2500) return false;
            // The last idle action may spend a hand trap to absorb an attack.
            // Against original-ATK burn, minimize the damage even in defence.
            bool burn = Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsAttack() && !c.IsDisabled() &&
                EffectText(c).Contains("inflict damage to your opponent equal to that opponent's monster's original atk"));
            var best = Duel.MainPhase.MonsterSetableCards.Where(c => c.Level > 0 && c.Level <= 4)
                .Where(c => close || Bot.Hand.Any(h => h != c && h.IsCode(c.Id)))
                .OrderBy(c => burn ? c.Attack : 0)
                .ThenByDescending(c => c.HasType(CardType.Flip))
                .ThenByDescending(c => Bot.Hand.Any(h => h != c && h.IsCode(c.Id)))
                .ThenByDescending(IsMulcharmy)
                .ThenByDescending(c => c.Defense).FirstOrDefault();
            if (best == null || best != Card) return false;
            _normalSpent = true;
            return true;
        }

        private int ProjectedBattleDamage(int power, bool attackPosition, bool sharedDamage = false, bool reflectionOnly = false)
        {
            int worst = 0;
            foreach (ClientCard enemy in Enemy.GetMonsters().Where(c => c.IsFaceup() && c.IsAttack()))
            {
                int damage = attackPosition && !reflectionOnly ? Math.Max(0, enemy.Attack - power) : 0;
                if (ReflectedBattle(enemy))
                {
                    // Count only repeats with a visible, payable cost.
                    int attacks = 1;
                    if (!enemy.IsDisabled() && Clauses(EffectText(enemy)).Any(t =>
                        t.Contains("detach 1 material") && t.Contains("attack again") && !t.Contains("once per turn")))
                        attacks += enemy.OverlayCount;
                    damage = Math.Max(damage, Math.Max(0, power - enemy.Attack) * attacks * (sharedDamage ? 2 : 1));
                }
                worst = Math.Max(worst, damage);
            }
            return worst;
        }

        private bool SharesBattleDamage(ClientCard body)
        {
            return body.EquipCards.Any(c => c.IsFaceup() && !c.IsDisabled() &&
                EffectText(c).Contains("both players take any battle damage"));
        }

        private bool ReflectedLethal(ClientCard body)
        {
            if (body.Location != CardLocation.MonsterZone || !body.IsFaceup()) return false;
            bool shared = SharesBattleDamage(body);
            int power = body.IsAttack() ? body.Attack : body.Defense;
            return ProjectedBattleDamage(power, body.IsAttack(), shared, true) >= Bot.LifePoints;
        }

        private bool StopsReflectedLethal(int owner, int id, IList<ClientCard> group)
        {
            if (Duel.Player != 1 || Duel.Phase >= DuelPhase.Main2 || id != CardId.ElShaddollWinda ||
                (owner != CardId.ElShaddollFusion && owner != CardId.DracotailFaimena) ||
                !group.Any(ReflectedLethal)) return false;
            var fusion = NamedCard.Get(id);
            return fusion != null && ProjectedBattleDamage(fusion.Defense, false) < Bot.LifePoints &&
                !Bot.GetMonsters().Any(c => !group.Contains(c) && ReflectedLethal(c));
        }

        private bool ShaddollMonsterRepos()
        {
            if (Card != null && Card.IsFaceup() && Enemy.GetMonsters().Any(c => c.IsAttack() && ReflectedBattle(c)))
            {
                bool shared = SharesBattleDamage(Card);
                int attackHit = ProjectedBattleDamage(Card.Attack, true, shared);
                int defenceHit = ProjectedBattleDamage(Card.Defense, false, shared);
                if ((attackHit >= Bot.LifePoints) != (defenceHit >= Bot.LifePoints))
                    return Card.IsAttack() ? attackHit >= Bot.LifePoints : defenceHit >= Bot.LifePoints;
            }
            if (Card != null && Card.IsFacedown() && Card.HasType(CardType.Flip))
            {
                bool liveWendikuruhu = Bot.GetMonsters().Any(c => c.IsFaceup() &&
                    !c.IsDisabled() && c.IsCode(CardId.ReeshaddollWendikuruhu));
                int flipFuel = Bot.GetMonsters().Count(c =>
                    c.IsFacedown() && c.HasType(CardType.Flip));
                // Wendikuruhu cannot perform its opponent-turn position change
                // without one face-down Flip monster. Develop surplus bodies,
                // but never let the generic battle routine expose the last fuel.
                if (liveWendikuruhu && flipFuel <= 1)
                    return false;
                if (!EffectUsed(Card.Id) && CanBreakWindaStall(Card)) return true;
            }
            if (Card != null && Card.IsFaceup() && Card.IsCode(CardId.TohushaddollGrysta,CardId.ReeshaddollWendikuruhu) && !HasSafeLethalOnBoard())
            {
                if (Card.IsAttack() && Enemy.GetMonsters().Any(c=>c.IsFaceup() && c.Attack>Card.Attack)) return true;
                if (!Card.IsAttack())
                {
                    int otherDamage = Bot.GetMonsters().Where(c=>c!=Card && c.IsFaceup() && c.IsAttack() && !_schismBodies.Contains(c)).Sum(c=>Math.Max(0,c.Attack));
                    return Enemy.GetMonsterCount()==0 && Enemy.GetSpellCount()==0 && !_schismBodies.Contains(Card) &&
                        Card.Attack>0 && otherDamage+Card.Attack>=Enemy.LifePoints;
                }
            }
            return DefaultMonsterRepos();
        }

        private IList<ClientCard> SelectVoidSearch(IList<ClientCard> cards, int min, int max)
        {
            List<ClientCard> selected = new List<ClientCard>();
            CardType usedTypes = _voidRevealedType;
            while (selected.Count < max)
            {
                ClientCard choice = cards
                    .Where(c => !selected.Contains(c) && (usedTypes & GetBaseType(c)) == 0)
                    .OrderByDescending(VoidSearchScore)
                    .FirstOrDefault();
                if (choice == null)
                    break;
                selected.Add(choice);
                CardType type = GetBaseType(choice);
                usedTypes |= type;
                // SelectSubGroup normally asks for one card per SelectUnselect
                // packet. Remember committed types when the lifecycle permits;
                // global value ordering also remains correct if that transient
                // state is cleared between packets.
                _voidRevealedType |= type;
            }
            return FillSelection(selected, cards, min, max);
        }

        // Hand and freshly offered deck cards can arrive as code-only objects.
        // Respect every nonzero live attribute and never guess a field change.
        private static int MaterialAttribute(ClientCard card)
        {
            if (card.Attribute != 0 || card.Location == CardLocation.MonsterZone || card.Data == null)
                return card.Attribute;
            return card.Data.Attribute;
        }

        private bool LegalMaterialGroup(int id, IList<ClientCard> group)
        {
            if (group.Any(c => c == null || !c.IsMonster())) return false;
            if (id == CardId.ElShaddollMeshachrer)
            {
                if (group.Count != 3) return false;
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                        if (i != j && IsShaddollMonster(group[i]) && (MaterialAttribute(group[j]) & (int)CardAttribute.Dark) != 0 &&
                            (MaterialAttribute(group[3-i-j]) & (int)CardAttribute.Earth) != 0) return true;
                return false;
            }
            if (group.Count != 2) return false;
            ClientCard a = group[0], b = group[1];
            int first = MaterialAttribute(a), second = MaterialAttribute(b);
            if (id == CardId.GranguignolDuskDragon)
            {
                int mask = (int)(CardAttribute.Light | CardAttribute.Dark);
                return a.CurrentCode == CardId.BlazingCartesia && (second & mask) != 0 ||
                    b.CurrentCode == CardId.BlazingCartesia && (first & mask) != 0;
            }
            if (id == CardId.ElShaddollApkallone)
                return first != 0 && second != 0 && IsShaddollMonster(a) && IsShaddollMonster(b) && first != second;
            CardAttribute required = id == CardId.ElShaddollConstruct ? CardAttribute.Light :
                id == CardId.ElShaddollWinda ? CardAttribute.Dark :
                id == CardId.ElShaddollShekhinaga ? CardAttribute.Earth :
                id == CardId.ElShaddollAnoyatyllis ? CardAttribute.Water :
                id == CardId.ReeshaddollWendikuruhu ? CardAttribute.Wind : 0;
            return required != 0 && (IsShaddollMonster(a) && (second & (int)required) != 0 ||
                IsShaddollMonster(b) && (first & (int)required) != 0);
        }

        private List<ClientCard> AvailableMaterials(int owner)
        {
            IEnumerable<ClientCard> pool = Bot.GetMonsters();
            if (owner != CardId.ShaddollSchism) pool = pool.Concat(Bot.Hand);
            if (owner == CardId.ShaddollSchism || owner == CardId.TohushaddollGrysta || owner == CardId.TearlamentsScheiren)
                pool = pool.Concat(Bot.Graveyard);
            if (owner == CardId.DracotailFaimena && Card != null && Card.IsCode(CardId.DracotailFaimena)) pool = pool.Where(c => c != Card);
            return pool.Where(c => c != null && c.IsMonster()).Distinct().ToList();
        }
        private int MaterialValue(ClientCard c, int owner, int target, RoutePlan route)
        {
            bool banish = owner == CardId.ShaddollSchism || owner == CardId.TohushaddollGrysta || GraveDestinationBlocked();
            int score = c.Location == CardLocation.Grave ? 55 : c.Location == CardLocation.Deck ? 85 : -45;
            // Higher links resolve first. Keep the exact card promised to
            // Wendikuruhu if Scheiren has another legal material. A forced
            // choice must still be playable when there is no alternative.
            if (owner == CardId.TearlamentsScheiren && c.Location == CardLocation.Grave &&
                Duel.SolvingChainIndex > 1 && Duel.CurrentChainInfo.Take(Duel.SolvingChainIndex - 1)
                    .Where((link, index) => !Duel.NegatedChainIndexList.Contains(index + 1))
                    .Any(link => link.ActivatePlayer == 0 && link.ActivateLocation == CardLocation.Grave &&
                        link.IsActivateCode(CardId.ReeshaddollWendikuruhu) && link.Targets.Contains(c)))
                score -= 180;
            if (c.Location == CardLocation.Deck && !IsShaddollMonster(c)) score -= IsHandTrap(c) ? 95 : 60;
            if (c.Location == CardLocation.Deck && IsShaddollMonster(c) && EffectUsed(c.Id)) score -= 60;
            if (!banish && c.Location != CardLocation.Grave && IsShaddollMonster(c))
            {
                if (!EffectUsed(c.Id) && ShaddollMainMonsterIds.Contains(c.Id)) score += Math.Max(0, ShaddollSendScore(c) - 25);
                if (c.HasType(CardType.Fusion) && HasRecoverableSpellTrap()) score += 45;
            }
            if (c.Location == CardLocation.Hand && IsHandTrap(c))
                score += IsMulcharmy(c) && Bot.GetFieldCount()>0 ? 45 : -(c.IsCode(CardId.MaxxC) ? 190 : 125);
            if (c.Location == CardLocation.Hand && route.Reserved.Contains(c.Id) && Bot.Hand.Count(h => h.IsCode(c.Id)) <= 1)
                score -= target == CardId.ReeshaddollWendikuruhu && c.IsCode(CardId.ReeshaddollWendi) ? 0 : 280;
            if (c.Location == CardLocation.MonsterZone && ShouldPreserveMonster(c) && !EnemyThreatens(c)) score -= 350;
            if (c.Location == CardLocation.MonsterZone && !EnemyThreatens(c)) score -= ControlEngineValue(c);
            if (c.Location == CardLocation.MonsterZone && EnemyThreatens(c)) score += 130;
            if (c.Location == CardLocation.MonsterZone && c.IsFaceup() && !c.IsDisabled() && c.Attack >= 1500 && !_schismBodies.Contains(c)) score -= 45;
            if (banish && c.Location == CardLocation.MonsterZone && c.HasType(CardType.Fusion)) score -= 150;
            if (c.Location == CardLocation.MonsterZone && IsUsefulFacedownFlip(c) && LiveMonster(CardId.ReeshaddollWendikuruhu) && !EnemyThreatens(c)) score -= 210;
            if (c.Location == CardLocation.MonsterZone && c.IsCode(CardId.ElShaddollWinda) && c.IsDisabled() && target == CardId.ElShaddollWinda) score += 220;
            if (target == CardId.ElShaddollMeshachrer && owner == CardId.TohushaddollGrysta && CanCommitArmageddonMesh() &&
                c.IsCode(CardId.ArmageddonKnight, CardId.Mathematician) && c.Location == CardLocation.MonsterZone) score += 500;
            if (target == CardId.ElShaddollMeshachrer && owner == CardId.TohushaddollGrysta &&
                c.Location == CardLocation.Grave && c.IsCode(CardId.TohushaddollGrysta, CardId.ShaddollSquamata, CardId.ElShaddollApkallone)) score += 120;
            if (target == CardId.ReeshaddollWendikuruhu && route.Goal == RouteGoal.ConstructControl &&
                c.IsCode(CardId.ReeshaddollWendi, CardId.ElShaddollConstruct)) score += 160;
            return score;
        }
        private bool FusionAllowedByEffect(int owner, int id)
        {
            return FusionAllowedByEffect(owner, id, _shaddollExtraDeckLock);
        }

        private static bool FusionAllowedByEffect(int owner, int id, bool shaddollLock)
        {
            if (id == CardId.GranguignolDuskDragon)
                return !shaddollLock && (owner == CardId.BlazingCartesia || owner == CardId.DracotailFaimena || owner == CardId.TearlamentsScheiren);
            if (!ShaddollFusionIds.Contains(id)) return false;
            if (owner == CardId.DracotailFaimena)
            {
                NamedCard data = NamedCard.Get(id);
                return data != null && (data.Race & (int)(CardRace.Dragon | CardRace.SpellCaster)) != 0;
            }
            if (owner == CardId.BlazingCartesia)
            {
                NamedCard data = NamedCard.Get(id);
                return data != null && data.Level >= 8;
            }
            return true;
        }
        private bool FusionGroupAllowedByEffect(int owner, IList<ClientCard> group)
        {
            if (owner == CardId.TearlamentsScheiren)
                return group.Any(c=>c.IsCode(CardId.TearlamentsScheiren) && c.Location==CardLocation.Grave);
            return true;
        }
        // Forward search for the non-Lev Fusion opening. Each successor includes
        // the material movement and known deterministic trigger outcomes.
        // Only public information is read. Unknown hand identities remain unknown.
        private sealed class PublicOpponentState
        {
            public int HandCount, Summons, Life;
            public EngineBlock Blocks;
            public List<int> Field=new List<int>(), Grave=new List<int>(), Removed=new List<int>(), KnownSet=new List<int>(), Spent=new List<int>(), Chain=new List<int>();
            public bool HasNegate, HasGraveThreat, HasFusionThreat, HasSummonThreat, HasRemoval;
            public readonly List<int> SpellResponses = new List<int>();
            public readonly List<int> MonsterResponses = new List<int>();
            public readonly List<int> HandResponses = new List<int>();
            public string Key()
            {
                return string.Join("|",new[]{Field,Grave,Removed,KnownSet,Spent,SpellResponses,MonsterResponses,HandResponses}.Select(a=>string.Join(",",a.OrderBy(i=>i))))+
                    "|"+string.Join(",",Chain)+"|"+HandCount+"|"+Summons+"|"+Life+"|"+Blocks+"|"+HasNegate+"|"+HasGraveThreat+"|"+HasFusionThreat+"|"+HasSummonThreat+"|"+HasRemoval;
            }
        }
        private PublicOpponentState ReadPublicOpponent()
        {
            var x=new PublicOpponentState{HandCount=Enemy.Hand.Count,Summons=_opponentSpecialSummonsThisTurn,Life=Enemy.LifePoints,Blocks=CurrentEngineBlocks()};
            foreach(var c in Enemy.GetMonsters().Concat(Enemy.GetSpells()))
            {
                if(c==null)continue;
                if(c.IsFacedown())
                {
                    x.KnownSet.Add(KnownOpponentSetId(c));
                    continue;
                }
                x.Field.Add(c.Id);
                if(c.IsDisabled()) {x.Spent.Add(c.Id);continue;}
                var cap=GetOpponentCapabilities(c);
                if (EnemyNegateCanAnswer(c, null, CardType.Spell, false)) x.SpellResponses.Add(c.Id);
                if (EnemyNegateCanAnswer(c, null, CardType.Monster, false)) x.HandResponses.Add(c.Id);
                if (EnemyNegateCanAnswer(c, null, CardType.Monster, true)) x.MonsterResponses.Add(c.Id);
                x.HasNegate = x.MonsterResponses.Count > 0;
                x.HasRemoval|=(cap&OpponentCapability.Removal)!=0;
                string t=EffectText(c);
                x.HasFusionThreat|=t.Contains("fusion summon");
                x.HasSummonThreat|=t.Contains("special summon");
            }
            x.Grave.AddRange(Enemy.Graveyard.Where(c=>c!=null).Select(c=>c.Id));
            x.Removed.AddRange(Enemy.Banished.Where(c=>c!=null&&c.IsFaceup()).Select(c=>c.Id));
            // Unknown cards contribute only a count. Never inspect a hidden
            // hand slot to infer a response, even on a previously revealed card.
            x.Spent.AddRange(_enemySpentNegateNames);
            x.Spent.AddRange(enemyResolvedEffectIdList);
            foreach(var l in Duel.CurrentChainInfo)if(l.ActivatePlayer==1)x.Chain.Add(l.ActivateId);
            foreach(int id in x.Grave.Concat(x.Removed))
            {
                var d=NamedCard.Get(id);if(d==null)continue;
                string t=(d.Description??"").ToLowerInvariant();
                x.HasFusionThreat|=t.Contains("fusion summon");
                x.HasSummonThreat|=t.Contains("special summon");
                x.HasGraveThreat|=x.Grave.Contains(id)&&(t.Contains("from your gy")||t.Contains("from the gy")||t.Contains("banish this card from your gy"));
            }
            return x;
        }
        // Search never holds a ClientCard or a MainPhase. A field copy can have
        // a different name, level, attribute and available damage than its print.
        private sealed class OpeningBody
        {
            public int Id, Code, Attribute, Level, Type, Sequence, Attack;
            public bool Disabled;

            public static OpeningBody Printed(int id)
            {
                var data = NamedCard.Get(id);
                if (data == null) return null;
                return new OpeningBody
                {
                    Id = id, Code = id, Attribute = data.Attribute, Level = data.Level, Type = data.Type,
                    Sequence = -1, Attack = id == CardId.ReeshaddollWendikuruhu ? 0 : Math.Max(0, data.Attack)
                };
            }

            public string Key()
            {
                return string.Join(":", Id, Code, Attribute, Level, Type, Sequence, Attack, Disabled);
            }
        }

        private sealed class OpeningOffers
        {
            public readonly Dictionary<int, CardLocation> Activations = new Dictionary<int, CardLocation>();
            public readonly HashSet<int> Sets = new HashSet<int>();

            public bool Allows(int id, CardLocation location)
            {
                CardLocation zones;
                return Activations.TryGetValue(id, out zones) && (zones & location) != 0;
            }

            public string Key()
            {
                return string.Join(",", Activations.OrderBy(p => p.Key).Select(p => p.Key + ":" + (int)p.Value)) +
                    "/" + string.Join(",", Sets.OrderBy(i => i));
            }
        }

        private static OpeningOffers ReadOpeningOffers(MainPhase menu)
        {
            if (menu == null) return null;
            var offers = new OpeningOffers();
            for (int i = 0; i < menu.ActivableCards.Count; i++)
            {
                var source = menu.ActivableCards[i];
                if (source == null || source.Controller != 0 || source.IsDisabled()) continue;
                int description = menu.ActivableDescs[i];
                if (description > 0 && description != source.Id * 16) continue;
                CardLocation zones;
                offers.Activations.TryGetValue(source.Id, out zones);
                offers.Activations[source.Id] = zones | source.Location;
            }
            foreach (var card in menu.MonsterSetableCards)
                if (card != null && card.Controller == 0) offers.Sets.Add(card.Id);
            return offers;
        }

        private sealed class OpeningState
        {
            public List<int> Hand=new List<int>(), Set=new List<int>(), Grave=new List<int>(), Extra=new List<int>();
            public List<OpeningBody> Field = new List<OpeningBody>();
            public List<int> SetSpells = new List<int>();
            public readonly Dictionary<int, int> MillSends = new Dictionary<int, int>();
            public bool DirectWindow, ShaddollLock, IncompatibleExtra, NoBanish, DeckSummonStopped;
            public int SpellSpace, Summons;
            public CardLocation FirstLocation;
            public int FirstSlotA = -1, FirstSlotB = -1;
            public string FirstResult;

            public bool Active(int id)
            {
                return Field.Any(body => body.Id == id && !body.Disabled);
            }

            public string ObservedKey()
            {
                return IncompatibleExtra + "|" + string.Join("|", new[] { Hand, Set, Grave, Extra, SetSpells }
                    .Select(zone => string.Join(",", zone.OrderBy(id => id)))) + "|" +
                    string.Join(",", Field.Select(body => body.Id).OrderBy(id => id)) + "|" +
                    string.Join(",", Deck.OrderBy(pair => pair.Key).Select(pair => pair.Key + ":" + pair.Value));
            }
            public Dictionary<int,int> Deck=new Dictionary<int,int>(), Choices=new Dictionary<int,int>();
            public HashSet<int> Used=new HashSet<int>();
            public int FirstOwner,FirstTarget,FirstA,FirstB,Depth;
            public string Outcome="";
            public HashSet<int> SimulatedResponses=new HashSet<int>();
            public string FirstKey()
            {
                return FirstOwner + ":" + FirstTarget + ":" + FirstA + ":" + FirstB + ":" +
                    (int)FirstLocation + ":" + FirstSlotA + ":" + FirstSlotB;
            }
            public bool Normal,Schism;
            public bool AwaitMill;
            public int SendPriority;
            public int GrystaFusion;
            public string Route = "";
            public string NextKey;
            public PublicOpponentState Opponent;
            public OpeningState Clone()
            {
                var n=(OpeningState)MemberwiseClone();
                n.Hand=new List<int>(Hand);n.Field=new List<OpeningBody>(Field);n.SetSpells=new List<int>(SetSpells);n.Set=new List<int>(Set);
                n.Grave=new List<int>(Grave);n.Extra=new List<int>(Extra);
                n.Deck=new Dictionary<int,int>(Deck);n.Choices=new Dictionary<int,int>(Choices);
                n.Used=new HashSet<int>(Used);n.SimulatedResponses=new HashSet<int>(SimulatedResponses);return n;
            }
            public bool Take(int id)
            {int count;if(!Deck.TryGetValue(id,out count)||count<=0)return false;Deck[id]=count-1;return true;}
            public void Choice(int owner,int target){if(Depth==1)Choices[owner]=target;}
            public string Key()
            {
                return ObservedKey() + "|" + string.Join(",", Field.Select(body => body.Key())) + "|" +
                    string.Join(",", Used.OrderBy(i => i)) + "|" + Normal + "|" + Schism + "|" + DirectWindow +
                    "|" + ShaddollLock + "|" + NoBanish + "|" + DeckSummonStopped + "|" + SpellSpace +
                    "|" + Summons + "|" + FirstKey() + "|" + Outcome + "|" +
                    string.Join(",", SimulatedResponses.OrderBy(i => i));
            }
        }
        private OpeningState _openingCommit;
        private string _nextOpening;
        private ClientCard _scheirenSource;
        private int _scheirenSend;
        private ClientCard _openingSource;
        private bool _openingSummonObserved;
        private readonly HashSet<ClientCard> _openingTriggerSources = new HashSet<ClientCard>();
        private MainPhase _planningMenu, _seenPlanningMenu;
        private readonly Dictionary<string,OpeningState> _openingCache=new Dictionary<string,OpeningState>();

        private void ClearOpeningCommit()
        {
            _openingCommit = null;
            _openingSource = null;
            _openingSummonObserved = false;
            _openingTriggerSources.Clear();
        }

        private void ObserveOpeningMove(ChainInfo link, ClientCard card, int from, int to)
        {
            if (_openingCommit == null) return;
            if (_openingSource != null && ReferenceEquals(link.RelatedCard, _openingSource) &&
                from == (int)CardLocation.Extra && to == (int)CardLocation.MonsterZone)
            {
                _openingSummonObserved = link.IsActivateCode(_openingCommit.FirstOwner) &&
                    card.IsCode(_openingCommit.FirstTarget);
                if (!_openingSummonObserved)
                    ClearOpeningCommit();
            }
            if (_openingCommit != null && _openingCommit.Choices.ContainsKey(card.Id) &&
                (ReferenceEquals(link.RelatedCard, _openingSource) || _openingTriggerSources.Contains(link.RelatedCard)) &&
                (to == (int)CardLocation.Grave || to == (int)CardLocation.MonsterZone && card.IsCode(CardId.ElShaddollConstruct)))
                _openingTriggerSources.Add(card);
        }

        private void ReconcilePlannedChain()
        {
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                ChainInfo link = Duel.CurrentChainInfo[i];
                if (link.ActivatePlayer != 0) continue;
                bool negated = Duel.NegatedChainIndexList.Contains(i + 1);
                if (_openingSource != null && ReferenceEquals(link.RelatedCard, _openingSource))
                {
                    if (negated || !_openingSummonObserved)
                    {
                        TraceDecision("REPLAN", "Opening Fusion did not produce its planned summon");
                        ClearOpeningCommit();
                    }
                    else
                        _openingSource = null;
                }
                if (_openingTriggerSources.Contains(link.RelatedCard) && negated)
                {
                    TraceDecision("REPLAN", "Opening trigger negated: " + link.ActivateId);
                    ClearOpeningCommit();
                }
                if (IsLevDump(link) && (negated || !_levDumpObserved))
                {
                    _levStarterInterrupted = true;
                    TraceDecision("REPLAN", "Lev dump did not resolve as planned; use remaining starters and retain the paid lock");
                }
                if (!negated) continue;
                if (link.IsActivateCode(CardId.ElShaddollMeshachrer) &&
                    link.ActivateLocation == CardLocation.MonsterZone)
                {
                    RecordMeshSearch(link);
                    TraceDecision("REPLAN", "Meshachrer search negated; check remaining bridge resources");
                }
            }
        }

        private bool IsLevDump(ChainInfo link)
        {
            return link.IsActivateCode(CardId.LevShaddollFusion) &&
                (link.ActivateDescription == Util.GetStringId(CardId.LevShaddollFusion, 0) ||
                 link.ActivateDescription <= 0 && !EffectUsed(CardId.LevShaddollFusion + 1));
        }
        private static bool OpeningShaddoll(int id)
        {return ShaddollMainMonsterIds.Contains(id)||ShaddollFusionIds.Contains(id);}
        private static bool OpeningMonster(int id)
        {var c=NamedCard.Get(id);return c!=null && (c.Type & (int)CardType.Monster)!=0;}
        private static bool OpeningLegal(int target, int first, int second)
        {
            return LegalPair(target, OpeningBody.Printed(first), OpeningBody.Printed(second));
        }

        private static bool LegalPair(int target, OpeningBody a, OpeningBody b)
        {
            if (a == null || b == null || (a.Type & (int)CardType.Monster) == 0 ||
                (b.Type & (int)CardType.Monster) == 0) return false;
            if (target == CardId.ElShaddollApkallone)
                return OpeningShaddoll(a.Code) && OpeningShaddoll(b.Code) && a.Attribute != b.Attribute;
            if (target == CardId.GranguignolDuskDragon)
            {
                int mask = (int)(CardAttribute.Light | CardAttribute.Dark);
                return a.Code == CardId.BlazingCartesia && (b.Attribute & mask) != 0 ||
                    b.Code == CardId.BlazingCartesia && (a.Attribute & mask) != 0;
            }
            CardAttribute attr = target == CardId.ElShaddollConstruct ? CardAttribute.Light :
                target == CardId.ElShaddollWinda ? CardAttribute.Dark :
                target == CardId.ElShaddollShekhinaga ? CardAttribute.Earth :
                target == CardId.ElShaddollAnoyatyllis ? CardAttribute.Water :
                target == CardId.ReeshaddollWendikuruhu ? CardAttribute.Wind : 0;
            return attr != 0 && (OpeningShaddoll(a.Code) && (b.Attribute & (int)attr) != 0 ||
                OpeningShaddoll(b.Code) && (a.Attribute & (int)attr) != 0);
        }

        private bool OpeningWindow()
        {
            return Duel.Player==0 && IsMainPhase() &&
                !GraveEngineBlocked() && !HasCriticalBlocker() && !FunctionalWinda() &&
                !WindaBlocksFurtherSummon() && !ShouldStopSpecialSummoning(CardLocation.Extra) &&
                !LiveMonster(CardId.ElShaddollMeshachrer) && !IsLevRouteActive() &&
                !ReserveArmageddonStarter() && !FlipEngineLive();
        }
        private OpeningState ReadOpeningState()
        {
            var x=new OpeningState{Normal=!_normalSpent,Schism=IsLiveSchism(),Opponent=ReadPublicOpponent()};
            x.Hand.AddRange(Bot.Hand.Select(c=>c.Id));x.Grave.AddRange(Bot.Graveyard.Select(c=>c.Id));
            x.ShaddollLock = _shaddollExtraDeckLock;
            x.IncompatibleExtra = _incompatibleExtraSummoned;
            x.Summons = _specialSummonsThisTurn;
            x.NoBanish = resolvedEffectIdList.Contains(_CardId.ArtifactLancea) ||
                Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) ||
                Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true);
            x.DeckSummonStopped = ShouldStopSpecialSummoning(CardLocation.Deck);
            x.DirectWindow = Duel.Player == 0 && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 &&
                Enemy.LifePoints > 0 && Enemy.GetMonsterCount() == 0 && Enemy.GetSpellCount() == 0;
            x.SpellSpace = Bot.SpellZone.Take(5).Count(c => c == null);
            x.SetSpells.AddRange(Bot.GetSpells().Where(c => c.IsFacedown() && !c.IsDisabled() &&
                c.IsCode(CardId.ElShaddollFusion, CardId.ShaddollFusion)).Select(c => c.Id));
            foreach (var c in Bot.GetMonsters().Where(c => !c.IsFacedown()))
            {
                x.Field.Add(new OpeningBody
                {
                    Id = c.Id, Code = c.CurrentCode, Attribute = c.Attribute, Level = c.Level, Type = c.Type,
                    Disabled = c.IsDisabled(), Sequence = c.Sequence,
                    Attack = !c.Attacked && c.IsAttack() && !_schismBodies.Contains(c) ? Math.Max(0, c.Attack) : 0
                });
            }
            if (Bot.HasInHand(CardId.TearlamentsScheiren) && Bot.Deck.Count > 3 &&
                !ShouldStopSpecialSummoning(CardLocation.Hand))
                foreach (var send in Bot.Hand.Where(IsShaddollMonster))
                    x.MillSends[send.Id] = ScheirenSendScore(send);
            x.Set.AddRange(Bot.GetMonsters().Where(c=>c.IsFacedown()).Select(c=>c.Id));
            x.Extra.AddRange(Bot.ExtraDeck.Select(c=>c.Id));x.Used.UnionWith(_usedEffects);
            foreach(int id in ControlSearchIds.Concat(ShaddollMainMonsterIds).Distinct())x.Deck[id]=Bot.GetCardCountInDeck(id);
            return x;
        }
        // Re-evaluate the actual post-mill state. No future mill or hidden draw
        // contributes a material. This branch spends two distinct GY cards.
        private static IEnumerable<OpeningState> GrystaContinuations(OpeningState state)
        {
            if (state.IncompatibleExtra || state.Used.Contains(CardId.TohushaddollGrysta) || state.Field.Count + state.Set.Count >= 5 ||
                state.NoBanish || state.Active(CardId.ElShaddollWinda)) yield break;
            var grave = state.Grave.Where(OpeningMonster).ToList();
            foreach (int target in state.Extra.Distinct().Where(ShaddollFusionIds.Contains))
            {
                for (int i = 0; i < grave.Count; ++i)
                for (int j = i + 1; j < grave.Count; ++j)
                {
                    if (!OpeningLegal(target, grave[i], grave[j])) continue;
                    var next = state.Clone();
                    next.Used.Add(CardId.TohushaddollGrysta);
                    next.Grave.Remove(grave[i]);
                    next.Grave.Remove(grave[j]);
                    next.Extra.Remove(target);
                    next.Field.Add(OpeningBody.Printed(target));
                    next.ShaddollLock = true;
                    next.Summons++;
                    next.GrystaFusion = target;
                    yield return next;
                }
            }
        }

        private bool CanLockIncomingSummons()
        {
            return Duel.Player == 0 && IsMainPhase() && Bot.HasInExtra(CardId.ElShaddollWinda) &&
                Enemy.GetMonsters().Any(c => c.IsFaceup() && c.IsSpecialSummoned) &&
                !GraveEngineBlocked() && !FunctionalWinda() && !ShouldStopSpecialSummoning(CardLocation.Extra);
        }

        private bool HasGraveMeshMaterials(bool beforeSend)
        {
            if (_incompatibleExtraSummoned) return false;
            // A mill is worth nothing until the materials are actually in the
            // grave. Keep Scheiren on the field when the DARK is already there.
            if (Duel.Player != 0 || !IsMainPhase() || !LiveMonster(CardId.TearlamentsScheiren) ||
                !Bot.HasInExtra(CardId.ElShaddollMeshachrer) || !Bot.HasInExtra(CardId.ElShaddollConstruct) ||
                !Bot.HasInDeck(CardId.LevShaddollFusion) || !DefaultCheckWhetherBotCanSearch() ||
                Bot.LifePoints <= 2 * MeshSearchCost || GraveEngineBlocked() ||
                WindaBlocksFurtherSummon() || ShouldStopSpecialSummoning(CardLocation.Extra) ||
                resolvedEffectIdList.Contains(_CardId.ArtifactLancea) ||
                Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) ||
                Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true))
                return false;
            if (beforeSend ? EffectUsed(CardId.TohushaddollGrysta) || !Bot.HasInDeck(CardId.TohushaddollGrysta) :
                !Bot.Graveyard.Any(c => c.IsCode(CardId.TohushaddollGrysta))) return false;
            return Bot.Graveyard.Any(shaddoll => shaddoll.IsCode(CardId.ShaddollSquamata) &&
                Bot.Graveyard.Any(dark => dark != shaddoll && dark.IsMonster() &&
                    (MaterialAttribute(dark) & (int)CardAttribute.Dark) != 0));
        }

        private bool CanSendGrystaForControl()
        {
            if (_incompatibleExtraSummoned) return false;
            if (Duel.Player != 0 || !IsMainPhase() || FunctionalBoard() || GraveEngineBlocked() ||
                IsLevRouteActive() || CanCommitArmageddonMesh() || EffectUsed(CardId.TohushaddollGrysta) ||
                WindaBlocksFurtherSummon() || ShouldStopSpecialSummoning(CardLocation.Extra)) return false;
            if (HasGraveMeshMaterials(true)) return true;
            var state = ReadOpeningState();
            state.Grave.Add(CardId.TohushaddollGrysta);
            return GrystaContinuations(state).Any(n => (n.GrystaFusion == CardId.ReeshaddollWendikuruhu &&
                OpeningGoal(n) >= 5) || (n.GrystaFusion == CardId.ElShaddollWinda && CanLockIncomingSummons()));
        }

        private static bool OpeningSchismReady(OpeningState x)
        {
            if (!x.Schism && (x.SpellSpace <= 0 || !x.Hand.Contains(CardId.ShaddollSchism))) return false;
            var g=x.Grave.Where(OpeningMonster).ToList();
            for(int i=0;i<g.Count;i++)for(int j=i+1;j<g.Count;j++)
                if(x.Extra.Any(t=>ShaddollFusionIds.Contains(t)&&OpeningLegal(t,g[i],g[j])))return true;
            return false;
        }
        private static int OpeningGoal(OpeningState x)
        {
            if (DirectFinish(x)) return 9;
            bool controller=x.Active(CardId.ReeshaddollWendikuruhu);
            bool copy=x.Set.Contains(CardId.TohushaddollGrysta)&&x.Grave.Any(i=>ShaddollMainMonsterIds.Contains(i)&&i!=CardId.TohushaddollGrysta);
            bool fuel=copy||x.Set.Any(i=>ShaddollMainMonsterIds.Contains(i)&&i!=CardId.TohushaddollGrysta&&i!=CardId.NaelshaddollAriel);
            bool schism=OpeningSchismReady(x),winda=x.Active(CardId.ElShaddollWinda);
            bool negate=x.Active(CardId.ElShaddollShekhinaga)&&x.Hand.Any(i=>OpeningShaddoll(i)||ShaddollSpellTrapIds.Contains(i));
            // Ordered predicates: the controller alone does not satisfy a goal.
            if(controller&&fuel&&schism&&copy)return 8;
            if(controller&&fuel&&schism)return 7;
            if(controller&&fuel&&copy)return 6;
            if(controller&&fuel)return 5;
            if(winda&&schism)return 4;
            if(winda||schism||negate)return 3;
            if(x.Set.Any(i=>i==CardId.ShaddollSquamata||i==CardId.ShaddollDragon||i==CardId.ShaddollBeast||i==CardId.ShaddollHedgehog||i==CardId.ReeshaddollWendi))return 2;
            return 0;
        }
        // Capability coverage is an ordered predicate, not a sum of threat weights.
        private static bool OpeningHasAnswer(OpeningState x)
        {
            if (DirectFinish(x)) return true;
            var o=x.Opponent;
            bool flip=x.Active(CardId.ReeshaddollWendikuruhu)&&x.Set.Any(i=>ShaddollMainMonsterIds.Contains(i));
            bool removal=x.Set.Contains(CardId.ShaddollSquamata)||x.Set.Contains(CardId.ShaddollDragon)||
                (x.Set.Contains(CardId.TohushaddollGrysta)&&x.Grave.Any(i=>i==CardId.ShaddollSquamata||i==CardId.ShaddollDragon));
            bool lockReady=x.Active(CardId.ElShaddollWinda)||OpeningSchismReady(x);
            bool negate=x.Active(CardId.ElShaddollShekhinaga)&&x.Hand.Any(i=>OpeningShaddoll(i)||ShaddollSpellTrapIds.Contains(i));
            if(o.HasFusionThreat||o.HasSummonThreat)return lockReady||negate||(flip&&removal);
            if(o.HasNegate||o.HasRemoval)return negate||(flip&&removal)||OpeningSchismReady(x);
            if(o.HasGraveThreat)return x.Hand.Contains(CardId.DrollLockBird)||x.Set.Contains(CardId.NaelshaddollAriel)||lockReady;
            return true;
        }
        private static bool OpeningBetter(OpeningState a,OpeningState b)
        {
            if(b==null)return true;
            bool aa=OpeningHasAnswer(a),ab=OpeningHasAnswer(b);if(aa!=ab)return aa;
            int ga=OpeningGoal(a),gb=OpeningGoal(b);if(ga!=gb)return ga>gb;
            int ha=a.Hand.Count(ControlHandTrap),hb=b.Hand.Count(ControlHandTrap);if(ha!=hb)return ha>hb;
            if(a.Hand.Count!=b.Hand.Count)return a.Hand.Count>b.Hand.Count;
            return a.Depth<b.Depth;
        }
        private static IEnumerable<OpeningState> OpeningTrigger(OpeningState x,int id,int depth)
        {
            if(depth>2||x.Used.Contains(id)){yield return x;yield break;}
            if(id==CardId.ReeshaddollWendi && !x.DeckSummonStopped && x.Field.Count+x.Set.Count<5 && !x.Active(CardId.ElShaddollWinda))
            {
                foreach(int set in ShaddollMainMonsterIds.Where(i=>i!=id))
                {var n=x.Clone();if(!n.Take(set))continue;n.Used.Add(id);n.Set.Add(set);n.Summons++;n.Choice(id,set);yield return n;}
            }
            else if (id == CardId.TohushaddollGrysta)
            {
                foreach (var fusion in GrystaContinuations(x)) yield return fusion;
            }
            else if(id==CardId.ShaddollSquamata)
            {
                foreach(int send in new[]{CardId.TohushaddollGrysta,CardId.ReeshaddollWendi,CardId.ShaddollHedgehog,CardId.ReshShaddollIncarnation,CardId.ShaddollDragon,CardId.ShaddollBeast})
                {var n=x.Clone();if(!n.Take(send))continue;n.Used.Add(id);n.Grave.Add(send);n.Choice(id,send);
                 foreach(var q in OpeningTrigger(n,send,depth+1))yield return q;}
            }
            else if (id == CardId.ShaddollHedgehog && (x.Opponent.Blocks & EngineBlock.Search) == 0)
            {
                foreach (int search in ShaddollMainMonsterIds.Where(i => i != id))
                {var n=x.Clone();if(!n.Take(search))continue;n.Used.Add(id);n.Hand.Add(search);n.Choice(id,search);yield return n;}
            }
            else if(id==CardId.ElShaddollConstruct||id==CardId.ElShaddollAnoyatyllis||id==CardId.ElShaddollWinda)
            {
                foreach(int recover in x.Grave.Where(i=>ShaddollSpellTrapIds.Contains(i)).Distinct())
                {var n=x.Clone();n.Grave.Remove(recover);n.Hand.Add(recover);n.Choice(id,recover);yield return n;}
            }
            // No credit for an unmodelled draw or optional effect.
            yield return x;
        }
        private static IEnumerable<OpeningState> OpeningAfterFusion(OpeningState x,int a,int b,int target)
        {
            foreach (var first in OpeningTrigger(x, a, 0))
            foreach (var state in OpeningTrigger(first, b, 0))
            {
                yield return state;
                if (target != CardId.ElShaddollConstruct) continue;
                foreach (int send in new[] { CardId.ShaddollHedgehog, CardId.ReeshaddollWendi,
                    CardId.ShaddollSchism, CardId.ReshShaddollIncarnation, CardId.ShaddollDragon, CardId.ShaddollSquamata })
                {
                    var n = state.Clone();
                    if (!n.Take(send)) continue;
                    n.Grave.Add(send);
                    n.Choice(target, send);
                    foreach (var result in OpeningTrigger(n, send, 0)) yield return result;
                }
            }
        }
        private static bool DirectFinish(OpeningState state)
        {
            return state.DirectWindow && state.Field.Sum(body => body.Attack) >= state.Opponent.Life;
        }

        private static IEnumerable<int> OpeningInterruptions(OpeningState x, int owner)
        {
            // Reserve at most one anonymous hand response per unrevealed slot.
            if (owner == CardId.ShaddollFusion || owner == CardId.BlazingCartesia)
            {
                int response = owner == CardId.ShaddollFusion ? -1 : -2;
                if (!x.SimulatedResponses.Contains(response) &&
                    x.Opponent.HandCount > x.SimulatedResponses.Count(id => id < 0))
                    yield return response;
            }
            var counters = owner == CardId.BlazingCartesia ? x.Opponent.MonsterResponses :
                owner == CardId.DracotailFaimena ? x.Opponent.HandResponses : x.Opponent.SpellResponses;
            foreach (int id in counters.Distinct())
                if (id > 0 && !x.SimulatedResponses.Contains(id)) yield return id;
        }

        private static CardLocation OpeningSource(OpeningState state, int owner, OpeningOffers offers)
        {
            if (state.Used.Contains(owner)) return 0;
            if (owner == CardId.BlazingCartesia)
                return state.Active(owner) && (offers == null || offers.Allows(owner, CardLocation.MonsterZone))
                    ? CardLocation.MonsterZone : 0;
            if (state.SetSpells.Contains(owner) && (offers == null || offers.Allows(owner, CardLocation.SpellZone)))
                return CardLocation.SpellZone;
            if (state.Hand.Contains(owner) && (owner == CardId.DracotailFaimena || state.SpellSpace > 0) &&
                (offers == null || offers.Allows(owner, CardLocation.Hand)))
                return CardLocation.Hand;
            return 0;
        }

        private static void SetFusionStep(OpeningState state, int owner, CardLocation from,
            int target, OpeningBody a, OpeningBody b)
        {
            // Only initial field copies have a sequence. Future bodies are
            // re-matched at the next actual menu before anything is committed.
            state.Depth++;
            if (state.Depth == 1)
            {
                state.FirstOwner = owner;
                state.FirstLocation = from;
                state.FirstTarget = target;
                state.FirstA = a.Id;
                state.FirstB = b.Id;
                state.FirstSlotA = a.Sequence;
                state.FirstSlotB = b.Sequence;
            }
            else if (state.Depth == 2)
                state.NextKey = string.Join(":", owner, target, a.Id, b.Id, (int)from, a.Sequence, b.Sequence);
        }

        private static IEnumerable<OpeningState> OpeningMoves(OpeningState x, OpeningOffers offers, PlanningBudget budget)
        {
            if (x.AwaitMill || budget.StopExpanding || DirectFinish(x)) yield break;
            // Do not assume a mill result. Search resumes only from an observed graveyard.
            if (x.Depth == 0 && !x.Used.Contains(CardId.TearlamentsScheiren) &&
                x.Field.Count + x.Set.Count < 5 &&
                (offers == null || offers.Allows(CardId.TearlamentsScheiren, CardLocation.Hand)))
            {
                foreach (var send in x.MillSends)
                {
                    var n = x.Clone();
                    n.Depth = 1;
                    n.AwaitMill = true;
                    n.FirstOwner = CardId.TearlamentsScheiren;
                    n.FirstLocation = CardLocation.Hand;
                    n.FirstTarget = send.Key;
                    n.SendPriority = send.Value;
                    n.Route = "Scheiren -> send " + send.Key + " -> observe mill";
                    n.Hand.Remove(n.FirstOwner);
                    n.Field.Add(OpeningBody.Printed(n.FirstOwner));
                    n.Summons++;
                    n.Hand.Remove(send.Key);
                    n.Grave.Add(send.Key);
                    n.Used.Add(n.FirstOwner);
                    yield return n;
                }
            }
            if (x.Normal && x.Field.Count + x.Set.Count < 5)
            {
                foreach (int id in x.Hand.Where(i => ShaddollMainMonsterIds.Contains(i) &&
                    i != CardId.TohushaddollGrysta && i != CardId.ShaddollBeast &&
                    (offers == null || offers.Sets.Contains(i))).Distinct())
                {
                    var n = x.Clone();
                    n.Normal = false;
                    n.Hand.Remove(id);
                    n.Set.Add(id);
                    n.Depth++;
                    n.Route += " set " + id;
                    if (n.Depth == 2) n.NextKey = "-1:" + id + ":0:0:0:-1:-1";
                    if (n.Depth == 1)
                    {
                        n.FirstOwner = -1;
                        n.FirstTarget = id;
                    }
                    yield return n;
                }
            }
            if (x.Active(CardId.ElShaddollWinda)) yield break;
            foreach (int owner in new[] { CardId.ShaddollFusion, CardId.ElShaddollFusion,
                CardId.DracotailFaimena, CardId.BlazingCartesia })
            {
                CardLocation from = OpeningSource(x, owner, offers);
                if (from == 0) continue;
                var paid = x.Clone();
                paid.Used.Add(owner);
                if (from == CardLocation.SpellZone)
                {
                    paid.SetSpells.Remove(owner);
                    paid.SpellSpace++;
                }
                else if (from == CardLocation.Hand) paid.Hand.Remove(owner);
                if (from != CardLocation.MonsterZone) paid.Grave.Add(owner);

                // Do not spend a face-down Flip body or the controller. A hand
                // copy of the same name remains a distinct legal material.
                var pool = paid.Hand.Where(OpeningMonster).Select(OpeningBody.Printed)
                    .Concat(paid.Field.Where(body => body.Id != CardId.ReeshaddollWendikuruhu)).ToList();
                for (int i = 0; i < pool.Count; i++)
                for (int j = i + 1; j < pool.Count; j++)
                {
                    var a = pool[i];
                    var b = pool[j];
                    foreach (int target in paid.Extra.Distinct())
                    {
                        if (budget.StopExpanding) yield break;
                        if (!FusionAllowedByEffect(owner, target, x.ShaddollLock) || !LegalPair(target, a, b)) continue;
                        if (owner == CardId.DracotailFaimena && target == CardId.ElShaddollWinda && !x.DirectWindow) continue;
                        var n = paid.Clone();
                        n.Extra.Remove(target);
                        foreach (var material in new[] { a, b })
                        {
                            if (!n.Field.Remove(material)) n.Hand.Remove(material.Id);
                            n.Grave.Add(material.Id);
                        }
                        if (n.Field.Count + n.Set.Count >= 5) continue;
                        n.Field.Add(OpeningBody.Printed(target));
                        // Set this before material triggers. A negated
                        // activation branches from paid, which has no summon.
                        if (!ShaddollFusionIds.Contains(target)) n.IncompatibleExtra = true;
                        n.Summons++;
                        n.Route += " " + owner + " -> " + target;
                        SetFusionStep(n, owner, from, target, a, b);
                        // A stopped activation spends the discard, but it does
                        // not consume the offered materials or summon a Fusion.
                        foreach (int response in OpeningInterruptions(x, owner))
                        {
                            var failed = paid.Clone();
                            SetFusionStep(failed, owner, from, target, a, b);
                            failed.SimulatedResponses.Add(response);
                            failed.Outcome += (failed.Outcome.Length == 0 ? "" : ",") + failed.Depth + ":" + response;
                            yield return failed;
                        }
                        foreach (var result in OpeningAfterFusion(n, a.Id, b.Id, target))
                        {
                            if (budget.StopExpanding) yield break;
                            if (result.Depth == 1) result.FirstResult = result.ObservedKey();
                            yield return result;
                        }
                    }
                }
            }
        }

        private OpeningState FindOpeningPlan()
        {
            var budget = DecisionBudget();
            if (_plannerLifetime.IsCancellationRequested || !Bot.DeckTrackingActive || !OpeningWindow()) return null;
            var root = ReadOpeningState();
            var offers = ReadOpeningOffers(AI.SelectingEffectYn ? null : _planningMenu);
            string key = root.Key() + "|" + root.Opponent.Key() + "|" + (offers == null ? "*" : offers.Key()) +
                "|" + _nextOpening + "|" + string.Join(",", root.MillSends.OrderBy(pair => pair.Key));
            OpeningState cached;
            if (_openingCache.TryGetValue(key, out cached)) return cached;
            if (_openingCache.Count >= 32) _openingCache.Clear();
            string next = _nextOpening;
            var result = budget.Run(() => SearchOpening(root, offers, next, budget));
            if (result == null) return null;
            if (!budget.StopExpanding) _openingCache[key] = result.Plan;
            TraceDecision("SEARCH", result.Detail);
            return result.Plan;
        }

        private sealed class OpeningResult
        {
            public OpeningState Plan;
            public string Detail;
        }

        private static OpeningResult SearchOpening(OpeningState root, OpeningOffers offers, string next, PlanningBudget budget)
        {
            // Four once-per-turn Fusion starters plus a Normal Set. The beam
            // stores one branch per first action and possible interruption.
            const int maxDepth = 5, width = 64, limit = 12000;
            var frontier = new List<OpeningState> { root };
            var seen = new HashSet<string> { root.Key() };
            var success = new Dictionary<string, OpeningState>();
            var recovery = new Dictionary<string, Dictionary<string, OpeningState>>();
            OpeningState mill = null;
            int visited = 0, reached = 0;
            while (frontier.Count > 0 && reached < maxDepth && visited < limit && !budget.StopExpanding)
            {
                var candidates = new List<OpeningState>();
                foreach (var parent in frontier)
                {
                    if (visited >= limit || budget.StopExpanding || candidates.Count >= 1024) break;
                    foreach (var x in OpeningMoves(parent, parent.Depth == 0 ? offers : null, budget))
                    {
                        if (++visited > limit || !budget.Visit() || candidates.Count >= 1024) break;
                        if (!seen.Add(x.Key())) continue;
                        reached = x.Depth;
                        if (x.AwaitMill)
                        {
                            if (mill == null || x.SendPriority > mill.SendPriority) mill = x;
                            continue;
                        }
                        string first = x.FirstKey();
                        OpeningState old;
                        if (x.Outcome.Length == 0)
                        {
                            if (!success.TryGetValue(first, out old) || OpeningBetter(x, old)) success[first] = x;
                        }
                        else
                        {
                            Dictionary<string, OpeningState> outcomes;
                            if (!recovery.TryGetValue(first, out outcomes))
                                recovery[first] = outcomes = new Dictionary<string, OpeningState>();
                            if (!outcomes.TryGetValue(x.Outcome, out old) || OpeningBetter(x, old)) outcomes[x.Outcome] = x;
                        }
                        candidates.Add(x);
                    }
                }
                if (budget.StopExpanding) break;
                var ranked = candidates.OrderByDescending(OpeningHasAnswer).ThenByDescending(OpeningGoal)
                    .ThenByDescending(x => x.Hand.Count(ControlHandTrap)).ThenByDescending(x => x.Hand.Count).ToList();
                var diverse = ranked.GroupBy(x => x.FirstKey() + "/" + x.Outcome).Select(g => g.First());
                frontier = diverse.Take(width / 2).Union(ranked).Take(width).ToList();
            }

            OpeningState best = null;
            int bestWorst = -1, bestValue = -1;
            foreach (var p in success)
            {
                if (budget.Expired) break;
                var x = p.Value;
                if (OpeningGoal(x) <= OpeningGoal(root) && !(OpeningHasAnswer(x) && !OpeningHasAnswer(root))) continue;
                Dictionary<string, OpeningState> outcomes;
                int worst = OpeningGoal(x);
                int visibleWorst = worst;
                if (recovery.TryGetValue(p.Key, out outcomes))
                {
                    foreach (var interrupted in outcomes.Values)
                    {
                        if (budget.Expired) break;
                        int goal = OpeningGoal(interrupted);
                        worst = Math.Min(worst, goal);
                        if (interrupted.SimulatedResponses.All(id => id > 0))
                            visibleWorst = Math.Min(visibleWorst, goal);
                    }
                }
                // Visible responses take precedence. An anonymous hand risk
                // breaks close ties but cannot veto an extra live interruption.
                int value = 4 * visibleWorst + worst;
                if (best == null || value > bestValue || value == bestValue &&
                    (OpeningBetter(x, best) || p.Key == next && !OpeningBetter(best, x)))
                {
                    best = x;
                    bestWorst = worst;
                    bestValue = value;
                }
            }
            if (mill != null && OpeningGoal(root) < 3 && (best == null || OpeningGoal(best) < 3))
                best = mill;
            return new OpeningResult
            {
                Plan = best,
                Detail = "beam depth=" + reached + "/" + maxDepth + " states=" + visited +
                    " interruption roots=" + recovery.Count + " worst recovery=" + bestWorst +
                    " route=" + (best == null ? "hold" : best.Route) +
                    (next == null ? "" : best != null && best.FirstKey() == next ? " resumed" : " repaired")
            };
        }

        private bool CommitOpeningFusion(int owner)
        {
            var plan = FindOpeningPlan();
            if (plan == null || plan.FirstOwner != owner || Card == null || Card.IsDisabled() ||
                Card.Location != plan.FirstLocation || ActivateDescription > 0 && ActivateDescription != Util.GetStringId(owner, 0) ||
                MatchOpeningFusion(plan, owner, Bot.ExtraDeck.Select(c => c.Id), AvailableMaterials(owner)) == null)
                return false;
            // Do not discard the quick Fusion on a quiet board for a
            // speculative second Fusion when we already have Winda in hand.
            if (owner == CardId.DracotailFaimena && Duel.Turn == 1 && plan.GrystaFusion != 0 &&
                !HasCriticalBlocker() && !plan.Opponent.HasRemoval && !plan.Opponent.HasNegate &&
                !plan.Opponent.HasSummonThreat && !plan.Opponent.HasFusionThreat &&
                Bot.HasInExtra(CardId.ElShaddollWinda) && OpeningLegal(CardId.ElShaddollWinda, plan.FirstA, plan.FirstB))
                return false;
            ClearOpeningCommit();
            _openingCommit = plan.Clone();
            _openingSource = Card;
            TraceDecision("FORWARD", owner + " -> " + plan.FirstTarget + " goal=" + OpeningGoal(plan) + " depth=" + plan.Depth);
            return true;
        }

        private FusionPlan OpeningFusion(int owner,IEnumerable<int> targets,IList<ClientCard> pool)
        {
            if (_openingSource == null || _openingCommit == null || _openingCommit.FirstOwner != owner ||
                (Duel.SolvingChainIndex > 0 && !ReferenceEquals(Duel.GetCurrentSolvingChainInfo()?.RelatedCard, _openingSource)))
                return null;
            var plan = MatchOpeningFusion(_openingCommit, owner, targets, pool);
            if (plan == null && Duel.SolvingChainIndex > 0)
            {
                TraceDecision("REPLAN", "Opening Fusion target or materials changed at resolution");
                ClearOpeningCommit();
            }
            return plan;
        }

        private static bool IsOpeningMaterial(ClientCard card, int id, int sequence)
        {
            if (card == null || card.Controller != 0 || !card.IsCode(id)) return false;
            return sequence < 0 ? card.Location == CardLocation.Hand :
                card.Location == CardLocation.MonsterZone && card.Sequence == sequence && !card.IsFacedown();
        }

        private FusionPlan MatchOpeningFusion(OpeningState p, int owner, IEnumerable<int> targets, IList<ClientCard> pool)
        {
            if(p==null||p.FirstOwner!=owner||!targets.Contains(p.FirstTarget))return null;
            var a = pool.FirstOrDefault(c => IsOpeningMaterial(c, p.FirstA, p.FirstSlotA));
            var b = pool.FirstOrDefault(c => c != a && IsOpeningMaterial(c, p.FirstB, p.FirstSlotB));
            if(a==null||b==null)return null;
            var group=new List<ClientCard>{a,b};
            if (!FusionAllowedByEffect(owner, p.FirstTarget) || !LegalMaterialGroup(p.FirstTarget, group) ||
                !ControlContractAllows(owner, p.FirstTarget, group)) return null;
            return new FusionPlan{Target=p.FirstTarget,Materials=group,Score=100};
        }
        private IList<ClientCard> OpeningChoice(int owner,IList<ClientCard> cards,int min,int max)
        {
            int id;
            if (_openingCommit == null || !_openingSummonObserved ||
                !_openingTriggerSources.Contains(Duel.GetCurrentSolvingChainInfo()?.RelatedCard) ||
                !_openingCommit.Choices.TryGetValue(owner, out id)) return null;
            var pick=SelectControlId(cards,min,max,id);
            if (pick == null)
            {
                TraceDecision("REPLAN", "Projected trigger choice unavailable: " + owner + " -> " + id);
                ClearOpeningCommit();
            }
            else
                _openingCommit.Choices.Remove(owner);
            return pick;
        }
        private FusionPlan BestFusionPlan(int owner, IEnumerable<int> targets, IList<ClientCard> pool, bool screen = false)
        {
            var projected=OpeningFusion(owner,targets,pool);
            if(projected!=null)return projected;
            RoutePlan route = CurrentPlan();
            FusionPlan best = null;
            // Equal scores keep the first legal group. Schism's Extra Deck menu
            // can reverse the activation order. Prefer the lock on a tie, while
            // still rescoring all offered targets and materials at resolution.
            if (owner == CardId.ShaddollSchism && Duel.Player == 1 && !FunctionalWinda() &&
                !HasUrgentPersistentSpellTrapEngine())
                targets = targets.OrderByDescending(id => id == CardId.ElShaddollWinda);
            foreach (int id in targets.Distinct())
            {
                if (!FusionAllowedByEffect(owner,id) || !Bot.HasInExtra(id)) continue;
                ClientCard fusion = Bot.ExtraDeck.FirstOrDefault(c => c.IsCode(id));
                if (fusion == null) continue;
                int targetValue = FusionTargetScore(fusion, owner);
                if (owner == CardId.ShaddollSchism && targetValue <= 0) continue;
                // Schism's original score is an activation/target utility gate, normalized here.
                if (owner == CardId.ShaddollSchism) targetValue /= 10;
                for (int i = 0; i < pool.Count; i++)
                    for (int j = i+1; j < pool.Count; j++)
                    {
                        if (id == CardId.ElShaddollMeshachrer)
                        {
                            for (int k = j+1; k < pool.Count; k++)
                                ConsiderFusion(ref best, owner, id, targetValue, route, new List<ClientCard>{pool[i],pool[j],pool[k]},screen);
                        }
                        else ConsiderFusion(ref best, owner, id, targetValue, route, new List<ClientCard>{pool[i],pool[j]},screen);
                    }
            }
            return best;
        }
        private bool OpensDirectFinish(int id,IList<ClientCard> group)
        {
            if (Duel.Player!=0 || Duel.Phase!=DuelPhase.Main1 || Enemy.GetMonsterCount()!=1) return false;
            NamedCard fusion=NamedCard.Get(id);
            ClientCard obstacle=Enemy.GetMonsters().FirstOrDefault();
            if (fusion==null || !CanCreditSchismRemoval(obstacle) || (obstacle.Attribute & fusion.Attribute)==0) return false;
            int damage=Bot.GetMonsters().Where(c=>!group.Contains(c) && c.IsFaceup() && c.IsAttack() && !_schismBodies.Contains(c))
                .Sum(c=>Math.Max(0,c.Attack));
            return damage>=Enemy.LifePoints && Enemy.LifePoints>0;
        }
        private bool SchismGroupAllowed(int id,IList<ClientCard> group)
        {
            if (OpensDirectFinish(id,group)) return true; // preserve attackers that can actually deliver damage
            if(!ControlContractAllows(CardId.ShaddollSchism,id,group)) return false;
            if(HasGrystaBody() && HasCopyFuel() &&
                group.Any(c=>c.Location==CardLocation.Grave && c.HasType(CardType.Flip) && IsShaddollMonster(c)) &&
                !Bot.Graveyard.Any(c=>!group.Contains(c) && c.HasType(CardType.Flip) && IsShaddollMonster(c) && !c.IsCode(CardId.TohushaddollGrysta)))
                return false; // do not turn the recurring copy engine off to gain a one-shot floodgate
            if (group.All(SafeSchismMaterial)) return true;
            if (id == CardId.ElShaddollWinda && group.Any(c=>c.Location==CardLocation.MonsterZone && c.IsCode(id) && EnemyThreatens(c)) &&
                !group.Any(c=>c.Location==CardLocation.MonsterZone && !c.IsCode(id) && ControlEngineValue(c)>100)) return true;
            if (group.Any(c=>c.Location==CardLocation.MonsterZone && (ShouldPreserveMonster(c) || IsUsefulFacedownFlip(c)) && !EnemyThreatens(c))) return false;
            int fieldFusionCount=group.Count(c=>c.Location==CardLocation.MonsterZone && c.HasType(CardType.Fusion));
            if (fieldFusionCount>1) return false;
            NamedCard fusion=NamedCard.Get(id);
            return fusion!=null && Enemy.GetMonsters().Any(c=>CanCreditSchismRemoval(c) && (c.Attribute&fusion.Attribute)!=0 && SchismRemovalScore(c)>=850);
        }
        private void ConsiderFusion(ref FusionPlan best, int owner, int id, int targetValue, RoutePlan route, List<ClientCard> group, bool screen)
        {
            if (!LegalMaterialGroup(id, group) || !FusionGroupAllowedByEffect(owner,group)) return;
            if(!ControlContractAllows(owner,id,group)) return;
            if(id==CardId.ReeshaddollWendikuruhu && !Bot.GetMonsters().Any(c=>c.IsFacedown()&&c.HasType(CardType.Flip)&&!group.Contains(c)) &&
                !((owner!=CardId.ShaddollSchism&&owner!=CardId.TohushaddollGrysta&&!GraveEngineBlocked()) &&
                  group.Any(c=>c.IsCode(CardId.ReeshaddollWendi)&&!EffectUsed(c.Id)) &&
                  ShaddollMainMonsterIds.Any(x=>x!=CardId.ReeshaddollWendi&&Bot.HasInDeck(x)))) return;
            if (owner == CardId.ShaddollSchism && !SchismGroupAllowed(id,group)) return;
            if(HasCriticalBlocker() && !FusionAnswersBlocker(owner,id,group) &&
                (CurrentEngineBlocks()&(EngineBlock.GraveDestination|EngineBlock.GraveEffects|EngineBlock.MonsterEffects))!=0)
                return;
            int score = targetValue + group.Sum(c => MaterialValue(c, owner, id, route));
            if (StopsReflectedLethal(owner, id, group)) score += 3000;
            if (owner == CardId.BlazingCartesia && id == CardId.ElShaddollConstruct && InterruptedKnight() &&
                group.Any(c => c.IsCode(CardId.BlazingCartesia) && c.Location == CardLocation.MonsterZone)) score += 500;
            if (owner == CardId.ShaddollFusion && id == CardId.ElShaddollWinda &&
                InterruptedKnight() && group.All(c => c.Location == CardLocation.Hand)) score += 500;
            if (owner == CardId.ShaddollSchism && OpensDirectFinish(id,group)) score += 1100;
            if (id == CardId.ElShaddollWinda && FunctionalWinda() && owner != CardId.ShaddollSchism) score -= 150;
            if (id == CardId.ElShaddollConstruct && Enemy.GetMonsters().Any(c => IsBattleObstacle(c) && c.IsSpecialSummoned &&
                CanApplyEffect(c, CardType.Monster, CardId.ElShaddollConstruct, EffectUse.Destroy, false))) score += 45;
            if (id == CardId.ElShaddollMeshachrer && owner != CardId.TohushaddollGrysta && !LiveLev()) score -= 45;
            score += ControlFusionGroupValue(owner,id,group);
            if (id == CardId.ElShaddollShekhinaga && !Bot.Hand.Any(c=>IsShaddollCard(c) && !group.Contains(c))) score -= 160;
            bool clears=FusionAnswersBlocker(owner,id,group);
            bool bestClears=best!=null && FusionAnswersBlocker(owner,best.Target,best.Materials);
            if (best != null && (bestClears && !clears || bestClears==clears && score <= best.Score)) return;
            FusionPlan candidate = new FusionPlan { Target = id, Score = score, Materials = group };
            if (screen && (owner == CardId.ElShaddollFusion || owner == CardId.DracotailFaimena || owner == CardId.BlazingCartesia || owner == CardId.ShaddollFusion) &&
                !PreserveControlBeforeFusion(owner,candidate,false)) return;
            best = candidate;
        }
        private int ControlFusionGroupValue(int owner, int id, IList<ClientCard> group)
        {
            bool banish = owner == CardId.ShaddollSchism || owner == CardId.TohushaddollGrysta || GraveDestinationBlocked();
            int value = 0;
            if (id == CardId.ReeshaddollWendikuruhu && !LiveMonster(id))
            {
                bool existingFuel = Bot.GetMonsters().Any(c => c.IsFacedown() && c.HasType(CardType.Flip) && !group.Contains(c));
                bool windaBlocksFollowup = Bot.GetMonsters().Concat(Enemy.GetMonsters()).Any(c => LimitsSpecialSummons(c) && !group.Contains(c));
                bool newFuel = !banish && !windaBlocksFollowup && group.Any(c => c.IsCode(CardId.ReeshaddollWendi) && !EffectUsed(c.Id)) && Bot.GetMonsterCount() < 5 && ShaddollMainMonsterIds.Any(x=>x!=CardId.ReeshaddollWendi && Bot.HasInDeck(x));
                if (existingFuel || newFuel) value += 170;
                else value -= 50;
            }
            if (id == CardId.ElShaddollWinda && group.Any(c=>c.IsCode(id) && c.Location==CardLocation.MonsterZone && (EnemyThreatens(c) || c.IsDisabled()))) value += 350;
            if (banish)
            {
                if (HasGrystaBody() || LiveMonster(CardId.ReeshaddollWendikuruhu))
                    value -= group.Where(c=>c.Location==CardLocation.Grave && c.HasType(CardType.Flip) && !c.IsCode(CardId.TohushaddollGrysta))
                        .Sum(c=>Bot.Graveyard.Count(x=>x.IsCode(c.Id))<=1 ? 75 : 15);
                if (LiveMonster(CardId.ReeshaddollWendikuruhu) && !HasGrystaBody() && group.Any(c=>c.IsCode(CardId.TohushaddollGrysta)) && HasArielRecovery()) value += 45;
            }
            return value;
        }
        private FusionPlan PlanFusion(int owner)
        {
            return BestFusionPlan(owner, Bot.ExtraDeck.Select(c => c.Id), AvailableMaterials(owner), true);
        }
        private bool WorthFusion(int owner, int floor = 25)
        {
            FusionPlan p = PlanFusion(owner);
            bool ok = p != null && p.Score >= floor;
            if (ok) TraceDecision("FUSION", owner + " -> " + p.Target + " value=" + p.Score);
            else TraceDecision("HOLD", "fusion " + owner + " rejected; no profitable known group");
            return ok;
        }
        private IList<ClientCard> SelectPlannedMaterials(IList<ClientCard> cards, int min, int max)
        {
            int owner = GetPromptOwnerId();
            if (_pendingFusionTargetId == 0 || (owner != 0 && owner != _pendingFusionOwnerId))
                return SelectByScore(cards, min, max, FusionMaterialScore);
            if(_selectedFusionGroup!=null)
            {
                var exact=cards.Where(c=>_selectedFusionGroup.Contains(c) && !_chosenFusionMaterials.Contains(c)).Take(max).ToList();
                if(exact.Count>=Math.Max(1,min))
                {
                    foreach(var c in exact) _chosenFusionMaterials.Add(c);
                    return exact;
                }
            }
            // The engine can ask for one material at a time. Prefer a group that contains already chosen instances.
            RoutePlan route = CurrentPlan();
            List<ClientCard> available = AvailableMaterials(owner).Concat(cards).Concat(_chosenFusionMaterials)
                .Where(c => c != null && c.IsMonster()).Distinct().ToList();
            List<ClientCard> required = _chosenFusionMaterials.ToList();
            List<ClientCard> best = null; int bestScore = int.MinValue;
            int size = _pendingFusionTargetId == CardId.ElShaddollMeshachrer ? 3 : 2;
            for (int i=0;i<available.Count;i++) for(int j=i+1;j<available.Count;j++)
            {
                if (size == 2) ConsiderPromptGroup(new List<ClientCard>{available[i],available[j]}, required, cards, owner, route, ref best, ref bestScore);
                else for(int k=j+1;k<available.Count;k++) ConsiderPromptGroup(new List<ClientCard>{available[i],available[j],available[k]}, required, cards, owner, route, ref best, ref bestScore);
            }
            IList<ClientCard> result;
            if (best == null || best.Count(c=>cards.Contains(c) && !_chosenFusionMaterials.Contains(c)) < Math.Max(1,min))
                result=SelectByScore(cards,min,max,c=>MaterialValue(c,owner,_pendingFusionTargetId,route)+FusionMaterialScore(c));
            else result=FillSelection(best.Where(c => cards.Contains(c) && !_chosenFusionMaterials.Contains(c)).OrderByDescending(c => MaterialValue(c,owner,_pendingFusionTargetId,route)).ToList(), cards,min,max);
            foreach (ClientCard c in result)
                if (!_chosenFusionMaterials.Add(c)) _chosenFusionMaterials.Remove(c);
            TraceDecision("MATERIAL", _pendingFusionTargetId + ":" + string.Join(",",result.Select(c=>c.Id)));
            return result;
        }
        private void ConsiderPromptGroup(List<ClientCard> group,List<ClientCard> required,IList<ClientCard> offered,int owner,RoutePlan route,ref List<ClientCard> best,ref int score)
        {
            if (!required.All(group.Contains) || !group.Any(c=>offered.Contains(c) && !required.Contains(c)) || !LegalMaterialGroup(_pendingFusionTargetId,group) || !FusionGroupAllowedByEffect(owner,group)) return;
            if(!ControlContractAllows(owner,_pendingFusionTargetId,group))return;
            if (owner==CardId.ShaddollSchism && !SchismGroupAllowed(_pendingFusionTargetId,group)) return;
            int value=group.Sum(c=>MaterialValue(c,owner,_pendingFusionTargetId,route)) + ControlFusionGroupValue(owner,_pendingFusionTargetId,group);
            if (_selectedFusionGroup != null && group.Count == _selectedFusionGroup.Count && group.All(_selectedFusionGroup.Contains)) value += 10000;
            if (owner==CardId.ShaddollSchism && OpensDirectFinish(_pendingFusionTargetId,group)) value+=1100;
            if (value>score) {score=value;best=group;}
        }

        private FusionPlan ConversionMaterials(ControlAction action)
        {
            bool first = action == ControlAction.FuseWithMesh;
            int target = first ? CardId.ReeshaddollWendikuruhu : CardId.ElShaddollShekhinaga;
            var mesh = Bot.GetMonsters().FirstOrDefault(c => c.IsCode(CardId.ElShaddollMeshachrer) && c.IsFaceup());
            var second = first ? Bot.Hand.FirstOrDefault(c => c.IsCode(CardId.ReeshaddollWendi)) :
                Bot.GetMonsters().FirstOrDefault(c => c.IsCode(CardId.ShaddollHedgehog) && c.IsFaceup());
            if (mesh == null || second == null || !Bot.HasInExtra(target) || !ReadyForSecondMesh() ||
                GraveEngineBlocked() || WindaBlocksFurtherSummon() || !first && !RecoverWind()) return null;
            var pair = new List<ClientCard> { mesh, second };
            return LegalMaterialGroup(target, pair) ? new FusionPlan { Target = target, Materials = pair } : null;
        }

        private IList<ClientCard> SelectFusionTarget(IList<ClientCard> cards, int min, int max, int ownerId)
        {
            List<ClientCard> allowed = cards.Where(c => FusionAllowedByEffect(ownerId,c.Id)).ToList();
            // Optional effects are screened at activation. If an already-resolving
            // mandatory prompt has no allowed option, keep the protocol legal.
            IList<ClientCard> pool = allowed.Count >= Math.Max(min, 1) ? allowed : cards;
            _chosenFusionMaterials.Clear(); _selectedFusionGroup = null;
            FusionPlan plan = ownerId == CardId.LevShaddollFusion ? null : BestFusionPlan(ownerId, pool.Select(c => c.Id), AvailableMaterials(ownerId), true);
            if (plan == null && ownerId != CardId.LevShaddollFusion)
                plan = BestFusionPlan(ownerId, pool.Select(c => c.Id), AvailableMaterials(ownerId));
            // Deck material permission belongs to the engine. Do not rule out offered Deck-only lines.
            bool deckWindow = ownerId == CardId.ShaddollFusion && EnemyDeckFusionWindow();
            List<ClientCard> ordered = pool.OrderByDescending(c => !deckWindow && plan != null && c.IsCode(plan.Target) ? 100000 : FusionTargetScore(c, ownerId)).ToList();
            IList<ClientCard> result=null;
            if (deckWindow && Bot.LifePoints <= MeshSearchCost && ConstructCanClearAttacker())
                result = SelectControlId(pool, min, max, CardId.ElShaddollConstruct);
            if (_pendingConversion == ControlAction.TributeWind && ownerId == CardId.LevShaddollFusion)
                result = SelectControlId(pool, min, max, CardId.ElShaddollMeshachrer);
            if ((_pendingConversion == ControlAction.FuseWithMesh && ownerId == CardId.ElShaddollFusion) ||
                (_pendingConversion == ControlAction.FuseShekhinaga && ownerId == CardId.ShaddollFusion))
            {
                var conversion = ConversionMaterials(_pendingConversion.Value);
                if (conversion != null)
                {
                    result = SelectControlId(pool, min, max, conversion.Target);
                    if (result != null) plan = conversion;
                }
                if (result == null)
                {
                    _pendingConversion = null;
                    TraceDecision("REPLAN", "Mesh conversion lost a target or material during the chain");
                }
            }
            if(ownerId==CardId.LevShaddollFusion && _goapConstructCommitted)
                result=SelectControlId(pool,min,max,CardId.ElShaddollConstruct);
            if(ownerId==CardId.ElShaddollFusion && _goapWendikuruhuCommitted)
            {
                var wendi=Bot.Hand.FirstOrDefault(c=>c.IsCode(CardId.ReeshaddollWendi));
                var construct=Bot.GetMonsters().FirstOrDefault(c=>c.IsCode(CardId.ElShaddollConstruct));
                if(wendi!=null && construct!=null)
                {
                    var group=new List<ClientCard>{wendi,construct};
                    if(LegalMaterialGroup(CardId.ReeshaddollWendikuruhu,group))
                    {
                        result=SelectControlId(pool,min,max,CardId.ReeshaddollWendikuruhu);
                        if(result!=null) plan=new FusionPlan{Target=CardId.ReeshaddollWendikuruhu,Materials=group};
                    }
                }
            }
            if(result==null) result=FillSelection(ordered,pool,min,max);
            if (result.Count > 0)
            {
                _pendingFusionTargetId = result[0].Id; _pendingFusionOwnerId = ownerId;
                if (plan != null && plan.Target == _pendingFusionTargetId) _selectedFusionGroup = plan.Materials.ToList();
                TraceDecision("TARGET", ownerId + " -> " + _pendingFusionTargetId);
                if (ownerId == CardId.ElShaddollFusion && Duel.Player == 1 &&
                    result[0].IsCode(CardId.ElShaddollApkallone) && HasPreparedLevControlBoard())
                    _levOpponentTurnBranch = true;
            }
            return result;
        }

        private bool PendingRemoval(ClientCard card)
        {
            if (_pendingRemoval.Contains(card)) return true;
            return Duel.CurrentChainInfo.Any(link=>link.ActivatePlayer==0 && link.Targets.Contains(card) &&
                (link.IsActivateCode(CardId.ShaddollDragon,CardId.ShaddollSquamata)));
        }
        private bool PendingNegation(ClientCard card)
        {
            return _pendingNegation.Contains(card) || Duel.CurrentChainInfo.Any(link=>link.ActivatePlayer==0 &&
                link.Targets.Contains(card) && link.IsActivateCode(CardId.ElShaddollApkallone,CardId.EffectVeiler));
        }
        private IList<ClientCard> SelectCoordinatedTarget(IList<ClientCard> cards,int min,int max,bool negate,bool cancelable,bool schism = false,int effectOwner = 0)
        {
            int owner = effectOwner != 0 ? effectOwner : GetPromptOwnerId();
            int action = owner == CardId.TohushaddollGrysta ? _grystaCopyId : owner;
            ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
            bool dragonDestroy = owner == CardId.ShaddollDragon && (solving != null ? solving.ActivateLocation == CardLocation.Grave : _dragonDestroyMode);
            EffectUse use = action == CardId.ShaddollSquamata || dragonDestroy ? EffectUse.Destroy : EffectUse.Bounce;
            Func<ClientCard,int> score;
            if (negate) score = ApkalloneNegateScore;
            else if (schism) score = SchismRemovalScore;
            else score = c => CanApplyEffect(c, CardType.Monster, owner, use, true) ? RemovalScore(c) : -10000;
            // A successful negate here stops a pending field link. An
            // already resolved search has no such payoff, even if the card
            // also has a Quick Effect it used in hand.
            List<ClientCard> ranked = cards.OrderByDescending(c=>CriticalBlocker(c) && score(c)>=0)
                .ThenByDescending(c => negate && CanNegatePendingMonster(c) && score(c) >= 0)
                .ThenByDescending(score)
                .ThenBy(c => negate && _fieldActivations.ContainsKey(c)).ToList();
            if (negate && owner == CardId.ElShaddollApkallone)
                TraceDecision("NEGATE-OPTIONS", string.Join(", ", ranked.Where(c => c.Controller == 1 && c.IsFaceup())
                    .Select(c => c.Id + "@" + c.Sequence + "=" + score(c) + FieldUseTrace(c) + (CanNegatePendingMonster(c) ? " pending" : ""))));
            if (dragonDestroy)
                TraceDecision("DRAGON-OPTIONS", string.Join(", ", ranked.Where(c => c.Controller == 1)
                    .Select(c => "@" + c.Sequence + "=" + score(c) + (c.IsFaceup() ? " face-up" :
                        KnownOpponentSetId(c) != 0 ? " revealed" : " unknown"))));
            if (cancelable && ranked.All(c=>score(c)<0)) return new List<ClientCard>();
            IList<ClientCard> chosen=FillSelection(ranked,cards,min,max);
            foreach(ClientCard c in chosen) { if (score(c)<0) continue; if(negate) _pendingNegation.Add(c); else _pendingRemoval.Add(c); }
            TraceDecision(negate ? "NEGATE" : "REMOVE",string.Join(",",chosen.Select(c=>c.Id)));
            return chosen;
        }
        private IList<ClientCard> SelectEnemyThreat(IList<ClientCard> cards, int min, int max)
        {
            List<ClientCard> ordered = cards
                .OrderByDescending(c=>CriticalBlocker(c) && RemovalScore(c)>=0)
                .ThenByDescending(RemovalScore)
                .ToList();
            return FillSelection(ordered, cards, min, max);
        }

        private IList<ClientCard> SelectArielTargets(IList<ClientCard> cards, int min, int max)
        {
            List<ClientCard> enemyTargets = cards
                .Where(c => c.Controller == 1 && GraveDisruptionScore(c) >= 300)
                .OrderByDescending(GraveDisruptionScore)
                .Take(Math.Min(3, max))
                .ToList();
            int targetCount = Math.Max(min, enemyTargets.Count);
            targetCount = Math.Min(targetCount, Math.Min(3, max));
            List<ClientCard> ordered = enemyTargets
                .Concat(cards.Where(c => !enemyTargets.Contains(c)).OrderByDescending(GraveDisruptionScore))
                .ToList();
            return FillSelection(ordered, cards, targetCount, targetCount);
        }

        private IList<ClientCard> SelectIds(IList<ClientCard> cards, int min, int max, params int[] ids)
        {
            List<ClientCard> ordered = new List<ClientCard>();
            foreach (int id in ids)
                ordered.AddRange(cards.Where(c => c.IsCode(id) && !ordered.Contains(c)));
            return FillSelection(ordered, cards, min, max);
        }

        private IList<ClientCard> SelectByScore(
            IList<ClientCard> cards, int min, int max, Func<ClientCard, int> score)
        {
            IList<ClientCard> chosen = FillSelection(cards.OrderByDescending(score).ToList(), cards, min, max);
            if (chosen.Count > 0 && (score.Method.Name == "MeshSearchScore" || score.Method.Name == "LevDumpScore" ||
                score.Method.Name == "ConstructSendScore" || score.Method.Name == "VoidDiscardScore" || score.Method.Name == "ApkalloneDiscardScore"))
                TraceDecision("CHOICE", score.Method.Name + "=" + string.Join(",",chosen.Select(c=>c.Id)));
            return chosen;
        }

        private IList<ClientCard> FillSelection(
            IList<ClientCard> preferred, IList<ClientCard> offered, int min, int max)
        {
            List<ClientCard> result = new List<ClientCard>();
            int targetCount = Math.Min(max, Math.Max(min, 1));
            if (targetCount <= 0) return result;
            foreach (ClientCard card in preferred)
            {
                if (card != null && offered.Contains(card) && !result.Contains(card))
                    result.Add(card);
                if (result.Count == targetCount)
                    break;
            }
            foreach (ClientCard card in offered)
            {
                if (result.Count >= targetCount)
                    break;
                if (!result.Contains(card))
                    result.Add(card);
            }
            return result;
        }

        private int FusionTargetScore(ClientCard card, int ownerId)
        {
            if (card.IsCode(CardId.GranguignolDuskDragon))
                return FusionAllowedByEffect(ownerId, card.Id) ? 200 : -10000;
            if (ownerId == CardId.ShaddollSchism) return SchismPlanScore(card.Id);
            if (_shaddollExtraDeckLock && !card.HasSetcode(ShaddollSetcode))
                return -1000;
            if (card.IsCode(CardId.ElShaddollWinda) && PreferEarlyWinda() &&
                (ownerId == CardId.ElShaddollFusion || ownerId == CardId.DracotailFaimena ||
                 ownerId == CardId.BlazingCartesia || ownerId == CardId.TohushaddollGrysta))
                return 420;
            if (ownerId == CardId.DracotailFaimena && Duel.Player == 1 &&
                card.IsCode(CardId.ElShaddollWinda))
                return FlipEngineLive() && _opponentSpecialSummonsThisTurn>1 ? 45 : 245;
            if (ownerId == CardId.TohushaddollGrysta &&
                (IsLevRouteActive() || CanCommitArmageddonMesh() || HasGraveMeshMaterials(false)) &&
                card.IsCode(CardId.ElShaddollMeshachrer))
                return 240;
            if (ownerId == CardId.LevShaddollFusion && _levRecycledWendikuruhu && card.IsCode(CardId.ElShaddollConstruct)) return 2400;
            if (ownerId == CardId.LevShaddollFusion && card.IsCode(CardId.ElShaddollWinda) && FunctionalWinda()) return -500;
            if (ownerId == CardId.LevShaddollFusion && card.IsCode(CardId.ReeshaddollWendikuruhu) &&
                !LiveMonster(card.Id))
            {
                if (Bot.GetMonsters().Any(c => c.IsFacedown() && c.HasType(CardType.Flip)))
                    return 275;
                // After paying Lev's cost, Apkallone can discard Wendi on
                // the next chain. Leave space for both Fusion and Flip.
                if (_levTributedApkallone != null && Bot.Graveyard.Contains(_levTributedApkallone) &&
                    !EffectUsed(CardId.ElShaddollApkallone) && Bot.HasInHand(CardId.ReeshaddollWendi) &&
                    Bot.GetMonsterCount() < 4 && CanSetFromWendi())
                    return 275;
                bool canSet = Duel.Player == 0 && !_normalSpent && Bot.GetMonsterCount() < 4 &&
                    Bot.Hand.Any(c => c.HasType(CardType.Flip) && c.Level <= 4);
                if (!canSet && !Enemy.GetMonsters().Any(c => c.IsFacedown()))
                    return 10;
            }
            if (ownerId == CardId.LevShaddollFusion &&
                (_levTributedMesh || Bot.HasInMonstersZone(CardId.ElShaddollMeshachrer)))
            {
                // The tribute removes Mesh before this prompt, so route evaluation
                // can transiently report Hold. Preserve the committed extension.
                if (card.IsCode(CardId.ElShaddollConstruct) && Duel.Player == 0 &&
                    (CanReachLevControlExtension() || (Bot.HasInHandOrInSpellZone(CardId.ElShaddollFusion) &&
                     Bot.HasInExtra(CardId.ReeshaddollWendikuruhu) && !EffectUsed(CardId.ReeshaddollWendi) &&
                     (Bot.HasInHand(CardId.ReeshaddollWendi) || (!EffectUsed(CardId.ShaddollHedgehog) &&
                      Bot.HasInDeck(CardId.ShaddollHedgehog) && Bot.HasInDeck(CardId.ReeshaddollWendi))))))
                    return 400;
                if (card.IsCode(CardId.ElShaddollWinda) && !CanReachLevControlExtension())
                    return Duel.Player == 0 && Bot.HasInHandOrInSpellZone(CardId.ElShaddollFusion) ? 20 : 235;
            }
            if (ownerId == CardId.ElShaddollFusion && card.IsCode(CardId.ElShaddollWinda) &&
                NeedElFusionLock()) return 400;
            if (ownerId == CardId.ElShaddollFusion && HasLevControlExtension() &&
                Bot.HasInMonstersZone(CardId.ElShaddollConstruct) &&
                card.IsCode(CardId.ReeshaddollWendikuruhu) && !LiveMonster(CardId.ReeshaddollWendikuruhu))
                return 270;
            if (ownerId == CardId.ElShaddollFusion && Duel.Player == 1 &&
                card.IsCode(CardId.ElShaddollApkallone) &&
                BestFutureApkalloneScore() >= 750)
                return 280;
            if (ownerId == CardId.TohushaddollGrysta && card.IsCode(CardId.ElShaddollWinda) &&
                CanLockIncomingSummons() && !Bot.GetMonsters().Any(c => c.IsFacedown() && c.HasType(CardType.Flip)) &&
                !HasCriticalBlocker() && !IsLevRouteActive() && !CanCommitArmageddonMesh()) return 320;
            if (ownerId == CardId.TohushaddollGrysta && Duel.Player == 1 &&
                _levOpponentTurnBranch && Bot.Hand.Any(IsShaddollCard) &&
                card.IsCode(CardId.ElShaddollShekhinaga))
                return 255;
            if (ownerId == CardId.ShaddollFusion && EnemyDeckFusionWindow() &&
                card.IsCode(CardId.ElShaddollApkallone) && !EffectUsed(CardId.ElShaddollApkallone + 1) &&
                Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c => CriticalBlocker(c) &&
                    CanApplyEffect(c, CardType.Monster, card.Id, EffectUse.Negate, true))) return 500;
            if (ownerId == CardId.ShaddollFusion && Duel.Player == 0 && card.IsCode(CardId.ElShaddollApkallone) &&
                (Enemy.GetMonsters().Any(LimitsSpecialSummons) ||
                 Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c=>EnemyNegateCanAnswer(c,null,CardType.Monster,true) && ApkalloneNegateScore(c)>0))) return 310;
            int score = 0;
            if (card.IsCode(CardId.ElShaddollWinda))
            {
                score = Duel.Player == 1 ? 130 : Duel.Phase == DuelPhase.Main2 ? 82 : 35;
                if (FunctionalWinda()) score -= 100;
                if (FlipEngineLive() && (Duel.Player==0 || _opponentSpecialSummonsThisTurn>1)) score -= 180;
            }
            else if (card.IsCode(CardId.ElShaddollConstruct))
            {
                score = 125;
                if (Enemy.GetMonsters().Any(c => IsBattleObstacle(c) && c.IsSpecialSummoned &&
                    CanApplyEffect(c, CardType.Monster, CardId.ElShaddollConstruct, EffectUse.Destroy, false))) score += 45;
            }
            else if (card.IsCode(CardId.ElShaddollApkallone))
            {
                bool liveFaceup = BestFutureApkalloneScore() > 0;
                score = liveFaceup ? (Duel.Player == 1 ? 125 : 104) : 10;
                if (FunctionalWinda() && liveFaceup) score += 15;
            }
            else if (card.IsCode(CardId.ElShaddollMeshachrer))
                score = Bot.LifePoints > 1600 && Bot.Hand.Count >= 2 ? 92 : 58;
            else if (card.IsCode(CardId.ReeshaddollWendikuruhu))
                score = LiveMonster(CardId.ReeshaddollWendikuruhu) ? 40 : Bot.GetMonsters().Any(c => c.IsFacedown() && c.HasType(CardType.Flip)) ? 230 : 145;
            else if (card.IsCode(CardId.ElShaddollShekhinaga))
                score = Bot.Hand.Any(IsShaddollCard) ? 85 : 60;
            else if (card.IsCode(CardId.ElShaddollAnoyatyllis))
                score = 30; // Do not infer a Spell/Trap revival strategy from hand/GY size alone.

            if (ShouldStopSpecialSummoning(CardLocation.Extra) && FunctionalBoard())
                score -= 60;
            return score;
        }

        private int FusionMaterialScore(ClientCard card)
        {
            if (PromptIs(CardId.ShaddollSchism))
                return SafeSchismMaterial(card) ?
                    (card.Location == CardLocation.Grave ? 1000 : 100) : -10000;
            // Reserve the three intended materials before generic scoring.
            if (_pendingFusionTargetId == CardId.ElShaddollMeshachrer &&
                _armageddonRouteStarted && !_armageddonMeshSummoned && !IsLevRouteActive())
            {
                if (card.IsCode(CardId.ArmageddonKnight, CardId.Mathematician) &&
                    card.Location == CardLocation.MonsterZone) return 2000;
                if (card.Location == CardLocation.Grave &&
                    card.IsCode(CardId.ShaddollSquamata, CardId.TohushaddollGrysta))
                    return 1900;
                if (card.Location == CardLocation.Hand) return -1000;
            }
            if (_pendingFusionTargetId == CardId.ElShaddollMeshachrer &&
                IsLevRouteActive() && _levRouteStage >= LevRouteStage.TohushaddollSent)
            {
                if (card.Location == CardLocation.Grave && card.IsCode(
                    CardId.ElShaddollApkallone,
                    CardId.ShaddollSquamata,
                    CardId.TohushaddollGrysta))
                    return 500;
                if (card.Location == CardLocation.Hand && IsShaddollCard(card))
                    return -600;
                if (card.Location == CardLocation.Hand)
                    return -500;
            }
            if (_pendingFusionTargetId == CardId.GranguignolDuskDragon)
            {
                if (card.IsCode(CardId.BlazingCartesia)) return 280;
                if (IsShaddollMonster(card)) return 220 + ShaddollSendScore(card);
                if (card.IsCode(CardId.AshBlossomJoyousSpring, CardId.EffectVeiler,
                    CardId.DrollLockBird, CardId.MaxxC,
                    CardId.MulcharmyFuwalos, CardId.MulcharmyPurulia)) return -100;
            }
            if (_pendingFusionTargetId == CardId.ReeshaddollWendikuruhu &&
                HasLevControlExtension())
            {
                if (card.IsCode(CardId.ElShaddollConstruct)) return 260;
                if (card.IsCode(CardId.ReeshaddollWendi)) return 250;
            }
            if (_pendingFusionTargetId == CardId.ElShaddollApkallone &&
                _levOpponentTurnBranch)
            {
                if (card.IsCode(CardId.ShaddollSquamata)) return 270;
                if (card.IsCode(CardId.NaelshaddollAriel)) return 260;
            }
            if (_pendingFusionTargetId == CardId.ElShaddollShekhinaga &&
                _levOpponentTurnBranch)
            {
                if (card.HasAttribute(CardAttribute.Earth) && !IsShaddollCard(card)) return 270;
                if (card.IsCode(CardId.TohushaddollGrysta)) return 260;
            }
            int score = 0;
            if (card.Location == CardLocation.Grave) score += 35;
            if (card.Location == CardLocation.Deck) score += 30;
            if (card.Location == CardLocation.MonsterZone && card.IsFacedown()) score += 16;
            if (card.Location == CardLocation.Hand) score -= 8;
            bool banishMaterial = PromptIs(CardId.ShaddollSchism) || PromptIs(CardId.TohushaddollGrysta);
            if (IsShaddollMonster(card) && !banishMaterial && card.Location != CardLocation.Grave &&
                !EffectUsed(card.Id)) score += Math.Max(0, ShaddollSendScore(card) - 25);
            if (banishMaterial && card.Location == CardLocation.Hand) score -= 50;
            if (card.IsCode(CardId.AshBlossomJoyousSpring, CardId.EffectVeiler,
                CardId.DrollLockBird, CardId.MaxxC,
                CardId.MulcharmyFuwalos, CardId.MulcharmyPurulia)) score -= 18;
            if (card.IsCode(CardId.BlazingCartesia, CardId.DracotailFaimena)) score -= 25;
            if (ShouldPreserveMonster(card)) score -= 300;
            if (banishMaterial && card.Location == CardLocation.MonsterZone &&
                card.IsFaceup() && card.HasType(CardType.Fusion) && !card.IsDisabled()) score -= 160;
            if (card.Id == _pendingFusionTargetId) score -= 100;
            return score;
        }

        private int LevDumpScore(ClientCard card)
        {
            // Preserve the Deployment reveal; do not spend it as a generic dump.
            if (card.IsCode(CardId.GranguignolDuskDragon)) return -10000;
            if (card.IsCode(CardId.LunalightPerfumeDancer) && CanWinBattleWithPerfume()) return 2100;
            if (card.IsCode(CardId.InfernoidEvil) && !Bot.HasInHand(CardId.VoidUnleashing) && (IsArmageddonLevRoute() || (VoidCanSearchNow() && LiveMonster(CardId.ElShaddollMeshachrer) &&
                !EffectUsed(CardId.VoidUnleashing) && !Bot.HasInHand(CardId.VoidUnleashing) &&
                (!Bot.HasInHandOrInSpellZone(CardId.ElShaddollFusion) || !Bot.HasInHandOrInSpellZone(CardId.ShaddollSchism)) &&
                Bot.HasInDeck(CardId.VoidUnleashing)))) return 2000;
            if (card.IsCode(CardId.ElShaddollApkallone) && CanStartLevPrimaryRoute()) return 1900;
            if (card.IsCode(CardId.InfernoidEvil) && Bot.HasInDeck(CardId.VoidUnleashing) &&
                HasVoidRevealInHand() && !Bot.HasInHandOrInSpellZone(CardId.VoidUnleashing)) return 126;
            if (card.IsCode(CardId.ElShaddollMeshachrer) && Bot.Graveyard.Any(IsShaddollMonster) &&
                Bot.GetMonsterCount() < 5) return 112;
            if (card.IsCode(CardId.ReeshaddollWendikuruhu) && HasRecoverableShaddollCard()) return 105;
            if (card.IsCode(CardId.ElShaddollConstruct) && HasRecoverableSpellTrap()) return 102;
            if (card.IsCode(CardId.ElShaddollApkallone)) return 100;
            if (card.IsCode(CardId.ElShaddollWinda, CardId.ElShaddollShekhinaga,
                CardId.ElShaddollAnoyatyllis)) return HasRecoverableSpellTrap() ? 88 : 40;
            return 10;
        }

        private int LevTributeScore(ClientCard card)
        {
            int score = card.GetDefensePower();
            if (card.Attack == 0) score -= 1000;
            if (card.IsDisabled()) score -= 800;
            if (card.IsCode(CardId.ElShaddollConstruct, CardId.ElShaddollApkallone)) score -= 300;
            return score;
        }

        private int ShaddollSendScore(ClientCard card)
        {
            if (_incompatibleExtraSummoned && card.IsCode(CardId.TohushaddollGrysta)) return -100;
            if (card.IsCode(CardId.ShaddollDragon) && Enemy.GetSpells().Any(c =>
                IsPersistentOpponentThreat(c) && OpponentThreatScore(c) >= 800) &&
                !EffectUsed(CardId.ShaddollDragon)) return 190;
            if (card.IsCode(CardId.ShaddollDragon) && Enemy.GetSpells().Any(c => c.IsFacedown() || !c.IsDisabled()) &&
                !EffectUsed(CardId.ShaddollDragon)) return 115;
            if (card.IsCode(CardId.NaelshaddollAriel) && UsefulEnemyGrave() &&
                !EffectUsed(CardId.NaelshaddollAriel)) return 110;
            if (card.IsCode(CardId.TohushaddollGrysta) && !EffectUsed(CardId.TohushaddollGrysta) &&
                HasFusionResources(true)) return 106;
            if (card.IsCode(CardId.ShaddollSquamata) && !EffectUsed(CardId.ShaddollSquamata)) return 102;
            if (card.IsCode(CardId.ShaddollHedgehog) && !EffectUsed(CardId.ShaddollHedgehog)) return 96;
            if (card.IsCode(CardId.ReeshaddollWendi) && CanSetFromWendi())
                return LiveMonster(CardId.ReeshaddollWendikuruhu) ? 175 : 112;
            if (card.IsCode(CardId.ShaddollBeast) && !EffectUsed(CardId.ShaddollBeast)) return 80;
            return IsShaddollCard(card) ? 25 : 5;
        }

        private int DiscardScore(ClientCard card)
        {
            // Used by effect-based discard prompts (Apkallone, Shekhinaga, Void).
            // Higher score = better net value when sent to GY by an effect.
            int copies = Bot.Hand.Count(c => c.IsCode(card.Id));
            if (IsLevRouteActive() && Bot.HasInMonstersZone(CardId.ElShaddollConstruct) &&
                Bot.HasInHand(CardId.ReeshaddollWendi) && Bot.HasInHand(CardId.ElShaddollFusion) &&
                card.IsCode(CardId.ArmageddonKnight)) return 160;
            if (ReservedForRoute(card)) return -800;
            if (card.IsCode(CardId.ArmageddonKnight) && copies <= 1 && !_normalSpent &&
                CanStartArmageddonRoute() && Bot.HasInDeck(CardId.ShaddollSquamata)) return -700;
            int score = copies > 1 ? 35 : 0;
            if (IsMulcharmy(card) && Bot.GetFieldCount()>0) return 105 + (FunctionalBoard() || FlipEngineLive() ? 70 : 0) + score;
            if (card.IsCode(CardId.VoidUnleashing) && !VoidHasPotentialPair()) return 200 + score;
            if (card.IsCode(CardId.LevShaddollFusion) && LiveLev()) return 115 + score;
            if (card.IsCode(CardId.AshBlossomJoyousSpring, CardId.MaxxC,
                CardId.EffectVeiler, CardId.DrollLockBird,
                CardId.MulcharmyFuwalos, CardId.MulcharmyPurulia))
                return score - (card.IsCode(CardId.MaxxC) ? 100 : 75);
            if (IsShaddollMonster(card) && !EffectUsed(card.Id))
                score += Math.Max(0, ShaddollSendScore(card) - 25);
            if (card.IsCode(CardId.ShaddollBeast) && !EffectUsed(card.Id) && Bot.Deck.Count > 1)
                score += 35;
            if (card.IsCode(CardId.ShaddollSchism, CardId.ElShaddollFusion, CardId.LevShaddollFusion) &&
                !Bot.HasInSpellZone(card.Id) && copies <= 1) score -= 120;
            if (card.IsCode(CardId.ShaddollFusion) && copies<=1 && EnemyDeckFusionWindow() && Bot.ExtraDeck.Any(c=>ShaddollFusionIds.Contains(c.Id))) score -= 145;
            if (card.IsCode(CardId.ShaddollFusion) && copies<=1 && !Bot.HasInSpellZone(card.Id)) score -= 35;
            if (IsShaddollMonster(card) && Bot.Hand.Count(IsShaddollMonster)<=1 && !Bot.HasInMonstersZone(CardId.ReeshaddollWendikuruhu) &&
                Bot.HasInHandOrInSpellZone(CardId.ElShaddollFusion)) score -= 80;
            if (IsShaddollCard(card) && LiveMonster(CardId.ElShaddollShekhinaga) && Bot.Hand.Count(IsShaddollCard)<=1) score -= 250;
            if (card.IsCode(CardId.BlazingCartesia, CardId.DracotailFaimena,
                CardId.TearlamentsScheiren, CardId.FusionDeployment, CardId.ArmageddonKnight)) score -= 45;
            if (IsLevRouteActive() && Bot.HasInMonstersZone(CardId.ElShaddollConstruct) &&
                card.IsCode(CardId.ReeshaddollWendi) && copies <= 1) score -= 500;
            return score;
        }

        private bool NeedWendiForQuickFusion()
        {
            // A newly searched trap cannot interrupt this Main Phase. Turn
            // Wendi into a DARK Flip and recheck Faimena after each draw.
            return Duel.Player == 1 && IsMainPhase() && !FunctionalBoard() && !GraveEngineBlocked() &&
                Bot.HasInHand(CardId.DracotailFaimena) && !ShouldStopSpecialSummoning(CardLocation.Deck) &&
                !Bot.Hand.Concat(Bot.GetMonsters()).Any(c => c.IsMonster() &&
                    (c.HasAttribute(CardAttribute.Dark) || (IsShaddollMonster(c) && !c.IsCode(CardId.ReeshaddollWendi)))) &&
                Bot.HasInExtra(CardId.ElShaddollWinda) && CanSetFromWendi() &&
                (Bot.HasInDeck(CardId.ShaddollSquamata) || Bot.HasInDeck(CardId.ShaddollDragon));
        }

        private int ApkalloneSearchScore(ClientCard card)
        {
            // A drawn Squamata already pays the discard. Acquire the missing
            // spell instead of another copy of a shared once-per-turn trigger.
            if (card.IsCode(CardId.ElShaddollFusion) && IsLevRouteActive() && ReadyForSecondMesh() &&
                CanContinueLevThroughSquamata() && Bot.HasInHand(CardId.ShaddollSquamata) &&
                Bot.LifePoints > 3 * MeshSearchCost && Bot.ExtraDeck.Count(c => c.IsCode(CardId.ElShaddollMeshachrer)) >= 2 &&
                !Bot.HasInHandOrInSpellZone(card.Id) && Bot.HasInDeck(CardId.VoidUnleashing) &&
                Bot.HasInDeck(CardId.ReeshaddollWendi) && Bot.HasInDeck(CardId.ShaddollHedgehog) &&
                Bot.HasInDeck(CardId.ReshShaddollIncarnation) && Bot.HasInDeck(CardId.ShaddollFusion))
                return 260;
            if (card.IsCode(CardId.ReeshaddollWendi) && NeedWendiForQuickFusion()) return 600;
            if (IsLevRouteActive() && CanContinueLevThroughSquamata() &&
                card.IsCode(CardId.ShaddollSquamata)) return 240;
            if (IsLevRouteActive() && !CanContinueLevThroughSquamata() &&
                CanContinueLevThroughGrysta() && !Bot.HasInHand(CardId.TohushaddollGrysta) &&
                card.IsCode(CardId.TohushaddollGrysta)) return 240;
            return ShaddollSearchScore(card);
        }

        private int ApkalloneDiscardScore(ClientCard card)
        {
            if (card.IsCode(CardId.ReeshaddollWendi) && NeedWendiForQuickFusion()) return 600;
            // A disrupted Lev line can leave only a face-up Hedgehog.
            // Apkallone discards by effect, so Wendi can still set a Flip
            // from Deck even when the Normal Summon was already spent.
            if (card.IsCode(CardId.ReeshaddollWendi) && LiveMonster(CardId.ReeshaddollWendikuruhu) &&
                !FlipEngineLive() && CanSetFromWendi()) return 300;
            if (IsLevRouteActive() && CanContinueLevThroughSquamata() &&
                card.IsCode(CardId.ShaddollSquamata)) return 240;
            if (IsLevRouteActive() && !CanContinueLevThroughSquamata() &&
                CanContinueLevThroughGrysta() && card.IsCode(CardId.TohushaddollGrysta)) return 240;
            return DiscardScore(card);
        }

        private int SquamataSendScore(ClientCard card)
        {
            if (_incompatibleExtraSummoned && card.IsCode(CardId.TohushaddollGrysta)) return -100;
            if (Duel.Player == 1 && LiveMonster(CardId.ElShaddollApkallone) &&
                card.IsCode(CardId.TohushaddollGrysta) && !EffectUsed(card.Id) &&
                Bot.Graveyard.Any(c => c.IsCode(CardId.ShaddollSquamata)) && Bot.HasInExtra(CardId.ElShaddollShekhinaga)) return 220;
            if ((IsLevRouteActive() || (_armageddonRouteStarted && !_armageddonMeshSummoned &&
                (Bot.HasInMonstersZone(CardId.ArmageddonKnight) || Bot.HasInMonstersZone(CardId.Mathematician)))) &&
                Bot.HasInExtra(CardId.ElShaddollMeshachrer) &&
                card.IsCode(CardId.TohushaddollGrysta)) return 240;
            return ShaddollSendScore(card);
        }

        private int ConstructSendScore(ClientCard card)
        {
            if (CanReachLevControlExtension())
            {
                if (!Bot.HasInHand(CardId.ReeshaddollWendi) && !EffectUsed(CardId.ShaddollHedgehog) && Bot.HasInDeck(CardId.ReeshaddollWendi) &&
                    card.IsCode(CardId.ShaddollHedgehog)) return 240;
                if (Bot.HasInHand(CardId.ReeshaddollWendi) &&
                    card.IsCode(CardId.ReshShaddollIncarnation)) return 235;
            }
            if (!LiveMonster(CardId.ReeshaddollWendikuruhu) && !EffectUsed(CardId.ShaddollHedgehog) && !Bot.HasInHand(CardId.ReeshaddollWendi) &&
                Bot.HasInDeck(CardId.ReeshaddollWendi) && card.IsCode(CardId.ShaddollHedgehog) &&
                Bot.HasInExtra(CardId.ReeshaddollWendikuruhu) && (Bot.HasInHandOrInSpellZone(CardId.ShaddollFusion) || Bot.HasInHandOrInSpellZone(CardId.ElShaddollFusion))) return 230;
            if (card.IsCode(CardId.ReeshaddollWendi) && !EffectUsed(card.Id) && Bot.GetMonsterCount() < 5 &&
                (LiveMonster(CardId.ReeshaddollWendikuruhu) || !FunctionalBoard()) && Bot.HasInDeck(CardId.TohushaddollGrysta)) return 185;
            return ContextualShaddollSendScore(card);
        }

        private int VoidDiscardScore(ClientCard card)
        {
            if (_voidOriginalType == CardType.Spell && card.IsCode(CardId.ShaddollSquamata) &&
                !EffectUsed(card.Id) && !IsLevRouteActive() && !Bot.HasInHand(CardId.LevShaddollFusion) &&
                Bot.HasInHand(CardId.ShaddollSchism) && Bot.HasInDeck(CardId.ReeshaddollWendi) &&
                CanSetFromWendi() && !Bot.Graveyard.Any(c => c.IsMonster())) return 400;
            // Preserve an unused starter and turn a duplicate Knight into discard fuel.
            if (card.IsCode(CardId.ArmageddonKnight) && Bot.Hand.Count(c => c.IsCode(card.Id)) > 1) return 300;
            // Do not spend the once-per-turn trigger or the only Ariel
            // before the Lev we just searched can actually start.
            if (Duel.Player == 0 && Bot.HasInHand(CardId.LevShaddollFusion) &&
                !EffectUsed(CardId.LevShaddollFusion) && !GraveEngineBlocked() &&
                card.IsCode(CardId.ShaddollSquamata, CardId.ReeshaddollWendi, CardId.NaelshaddollAriel))
                return -400; // Two Squamata still share the same trigger limit.
            if (card.IsCode(CardId.NaelshaddollAriel) && IsLevRouteActive() && !_normalSpent &&
                Bot.Banished.Any(c => c.IsCode(CardId.ShaddollSquamata))) return -400;
            // Void may discard any card, not only the revealed Shaddoll. Preserve
            // unique continuation pieces, then compare live GY value with the
            // opportunity cost of spending a non-engine card.
            if (Duel.Player == 0 && (IsLevRouteActive() || CurrentPlan().Goal == RouteGoal.MeshRecovery) &&
                Bot.HasInMonstersZone(CardId.ElShaddollMeshachrer) &&
                Bot.HasInExtra(CardId.ElShaddollConstruct) &&
                !EffectUsed(CardId.LevShaddollFusion + 1))
            {
                if (card.IsCode(CardId.ReeshaddollWendi) &&
                    Bot.Hand.Count(c => c.IsCode(CardId.ReeshaddollWendi)) == 1)
                    return -650;
                if (card.IsCode(CardId.ElShaddollFusion, CardId.ShaddollSchism) &&
                    Bot.Hand.Count(c => c.IsCode(card.Id)) == 1)
                    return -625;
                // Compare actual discard value below; non-engine is not automatically expendable.
            }
            if (IsLevRouteActive() && Bot.HasInMonstersZone(CardId.ElShaddollConstruct) &&
                Bot.HasInHand(CardId.ReeshaddollWendi) && Bot.HasInHand(CardId.ElShaddollFusion) &&
                Bot.Hand.All(c => c.IsCode(CardId.ReeshaddollWendi, CardId.ElShaddollFusion,
                    CardId.ShaddollSchism)) && card.IsCode(CardId.ShaddollSchism)) return 1000;
            if (card.IsCode(CardId.LevShaddollFusion) &&
                !EffectUsed(CardId.LevShaddollFusion) &&
                !Bot.HasInSpellZone(CardId.LevShaddollFusion)) return -500;
            if (card.IsCode(CardId.ShaddollSchism) &&
                !Bot.HasInSpellZone(CardId.ShaddollSchism) &&
                Bot.Hand.Count(c => c.IsCode(CardId.ShaddollSchism)) == 1) return -480;
            if (card.IsCode(CardId.ElShaddollFusion) && IsLevRouteActive() &&
                !Bot.HasInSpellZone(CardId.ElShaddollFusion) &&
                Bot.Hand.Count(c => c.IsCode(CardId.ElShaddollFusion)) == 1) return -470;
            if (IsLevRouteActive() && Bot.HasInMonstersZone(CardId.ElShaddollConstruct))
            {
                if (card.IsCode(CardId.ReeshaddollWendi, CardId.ElShaddollFusion,
                    CardId.ShaddollSchism) && Bot.Hand.Count(c => c.IsCode(card.Id)) == 1)
                    return -500;
            }
            return DiscardScore(card);
        }

        private int ScheirenSendScore(ClientCard card)
        {
            if (!IsShaddollMonster(card)) return IsMulcharmy(card) ? -200 : -300;
            int score = ShaddollSendScore(card) + 40;
            if (card.IsCode(CardId.ShaddollBeast)) score += 20;
            if (ReservedForRoute(card)) score -= 800;
            return score;
        }

        private int ArmageddonSendScore(ClientCard card)
        {
            if (EffectUsed(card.Id)) return -1000;
            if (card.IsCode(CardId.ShaddollSquamata) && CanStartArmageddonRoute()) return 220;
            return ContextualShaddollSendScore(card);
        }

        private bool CanDevelopArmageddonRoute()
        {
            if (_incompatibleExtraSummoned) return false;
            return Duel.Player == 0 && !FunctionalWinda() && ControlBoardScore() < 100 &&
                !HasPreparedLevControlBoard() && !_armageddonMeshSummoned;
        }

        private bool CanStartArmageddonRoute()
        {
            return CanDevelopArmageddonRoute() && !EffectUsed(CardId.ShaddollSquamata) &&
                !EffectUsed(CardId.TohushaddollGrysta) && Bot.HasInDeck(CardId.TohushaddollGrysta) &&
                Bot.HasInExtra(CardId.ElShaddollMeshachrer);
        }

        private int ContextualShaddollSendScore(ClientCard card)
        {
            if (_incompatibleExtraSummoned && card.IsCode(CardId.TohushaddollGrysta)) return -100;
            if (card.IsCode(CardId.LevShaddollFusion) && (LiveLev() || Bot.HasInHand(CardId.LevShaddollFusion))) return -250;
            if(ReservedFlipName(card.Id)) return -10000;
            if (EffectUsed(card.Id)) return -100;
            if (card.IsCode(CardId.TohushaddollGrysta) &&
                (FunctionalWinda() || ShouldStopSpecialSummoning(CardLocation.Extra))) return -100;
            if (card.IsCode(CardId.ReeshaddollWendi) &&
                (Bot.GetMonsterCount() >= 5 || (FunctionalWinda() && _specialSummonsThisTurn >= 1))) return -100;
            if (card.IsCode(CardId.ShaddollBeast) && Bot.Deck.Count > 1) return 135;
            if (card.IsCode(CardId.ShaddollHedgehog) && ShaddollMainMonsterIds.Any(Bot.HasInDeck))
                return Bot.Hand.Count <= 2 ? 145 : 105;
            if (card.IsCode(CardId.ShaddollDragon) && Enemy.GetSpellCount() > 0) return 175;
            if (card.IsCode(CardId.NaelshaddollAriel) && UsefulEnemyGrave()) return 150;
            return ShaddollSendScore(card);
        }

        private int ReshCostScore(ClientCard card)
        {
            if (card.IsCode(CardId.ElShaddollMeshachrer) &&
                Bot.Graveyard.Count(c => c.IsCode(CardId.ElShaddollMeshachrer)) > 1) return 300;
            int score = EffectUsed(card.Id) ? 110 : 25;
            if (card.IsCode(CardId.ShaddollBeast, CardId.ShaddollHedgehog,
                CardId.ShaddollDragon, CardId.ShaddollSquamata)) score += 15;
            if (card.IsCode(CardId.ElShaddollWinda, CardId.ElShaddollConstruct,
                CardId.ElShaddollApkallone, CardId.ReeshaddollWendikuruhu)) score -= 100;
            if (card.IsSpell() || card.IsTrap()) score -= 80;
            if (HasGrystaBody() && card.HasType(CardType.Flip) && !card.IsCode(CardId.TohushaddollGrysta) && Bot.Graveyard.Count(c=>c.IsCode(card.Id))<=1)
                score -= 60 + Math.Max(0,CopyEffectValue(card.Id))/3;
            return score;
        }

        private int ShaddollMonsterSearchScore(ClientCard card)
        {
            if (!_incompatibleExtraSummoned && card.IsCode(CardId.TohushaddollGrysta) && !EffectUsed(card.Id) && HasFusionResources(true)) return 110;
            if (card.IsCode(CardId.ShaddollSquamata) && !EffectUsed(card.Id)) return 100;
            if (EffectUsed(card.Id)) return 30;
            if (card.IsCode(CardId.ReeshaddollWendi) && Bot.GetMonsterCount() < 5) return 90;
            if (card.IsCode(CardId.NaelshaddollAriel) && UsefulEnemyGrave()) return 88;
            if (card.IsCode(CardId.ShaddollDragon) && Enemy.GetSpellCount() > 0) return 85;
            if (card.IsCode(CardId.ShaddollBeast)) return 70;
            return 20;
        }

        private int HedgehogMonsterSearchScore(ClientCard card)
        {
            if ((LiveLev() || CurrentPlan().Goal == RouteGoal.ConstructControl || Bot.HasInHandOrInSpellZone(CardId.ShaddollFusion) || Bot.HasInHandOrInSpellZone(CardId.ElShaddollFusion)) && LiveMonster(CardId.ElShaddollConstruct) &&
                !Bot.HasInHand(CardId.ReeshaddollWendi) && !EffectUsed(CardId.ReeshaddollWendi) &&
                card.IsCode(CardId.ReeshaddollWendi)) return 240;
            return ShaddollMonsterSearchScore(card);
        }

        private int ShaddollSearchScore(ClientCard card)
        {
            if (card.IsCode(CardId.LevShaddollFusion) &&
                Bot.HasInHandOrInSpellZone(CardId.LevShaddollFusion)) return -250;
            if (card.IsCode(CardId.ShaddollSchism) && !Bot.HasInHandOrInSpellZone(CardId.ShaddollSchism)) return 120;
            if (card.IsCode(CardId.ReshShaddollIncarnation) &&
                (Bot.Graveyard.Any(c => c.IsCode(CardId.ElShaddollWinda)) ||
                 Bot.GetMonsters().Any(c => c.IsFacedown() && c.HasType(CardType.Flip)))) return 116;
            if (card.IsCode(CardId.ElShaddollFusion) && !Bot.HasInHandOrInSpellZone(CardId.ElShaddollFusion)) return 112;
            if (card.IsCode(CardId.ShaddollFusion) && !Bot.HasInHandOrInSpellZone(CardId.ShaddollFusion)) return 108;
            if (!_incompatibleExtraSummoned && card.IsCode(CardId.LevShaddollFusion) && !Bot.HasInHandOrInSpellZone(CardId.LevShaddollFusion)) return 104;
            return card.IsMonster() ? ShaddollMonsterSearchScore(card) : 35;
        }

        private int VoidSearchScore(ClientCard card)
        {
            if (card.IsCode(CardId.ShaddollSchism, CardId.ElShaddollFusion) &&
                Bot.HasInHandOrInSpellZone(card.Id)) return -200;
            if (card.IsCode(CardId.LevShaddollFusion) &&
                Bot.HasInHandOrInSpellZone(CardId.LevShaddollFusion)) return -250;
            if (IsLevRouteActive() && (Bot.HasInMonstersZone(CardId.ElShaddollMeshachrer) ||
                Bot.HasInMonstersZone(CardId.ElShaddollConstruct)))
            {
                if (card.IsCode(CardId.ShaddollSchism) && !Bot.HasInHandOrInSpellZone(card.Id)) return 240;
                if (card.IsCode(CardId.ElShaddollFusion) && !Bot.HasInHandOrInSpellZone(card.Id)) return 235;
                if ((_voidRevealedType & CardType.Monster) == 0 &&
                    card.IsCode(CardId.ReeshaddollWendi)) return 230;
            }
            // Revealing a Spell rules out Lev. A single discarded Grysta with
            // no grave partner would have to banish live hand traps. Squamata
            // instead supplies both the DARK for Schism and a Wendi send.
            if (_voidOriginalType == CardType.Spell && card.IsCode(CardId.ShaddollSquamata) &&
                !EffectUsed(card.Id) && !IsLevRouteActive() && CanSetFromWendi() &&
                Bot.HasInDeck(CardId.ReeshaddollWendi) && Bot.HasInExtra(CardId.ElShaddollWinda) &&
                Bot.GetMonsterCount() == 0 && !Bot.Graveyard.Any(c => c.IsMonster()))
                return 128;
            if (card.IsCode(CardId.ShaddollSchism)) return 130;
            if (card.IsCode(CardId.LevShaddollFusion) && !_incompatibleExtraSummoned && !_shaddollExtraDeckLock &&
                !Bot.HasInHandOrInSpellZone(CardId.LevShaddollFusion)) return 125;
            if (card.IsCode(CardId.ElShaddollFusion)) return 115;
            if (card.IsCode(CardId.ShaddollFusion)) return Enemy.GetMonsters().Any(IsExtraDeckMonster) ? 122 : 105;
            if (!_incompatibleExtraSummoned && card.IsCode(CardId.TohushaddollGrysta) && HasFusionResources(true)) return 118;
            if (card.IsCode(CardId.ShaddollSquamata)) return 112;
            return ShaddollSearchScore(card);
        }

        private int MeshSearchScore(ClientCard card)
        {
            if (card.IsCode(CardId.VoidUnleashing) && Bot.HasInHand(CardId.VoidUnleashing)) return -500;
            if (!IsLevRouteActive() && IsArmageddonLevRoute() &&
                !Bot.HasInHandOrInSpellZone(CardId.LevShaddollFusion) &&
                card.IsCode(CardId.LevShaddollFusion)) return 2000;
            if (IsLevRouteActive() && card.IsCode(CardId.VoidUnleashing) &&
                !EffectUsed(CardId.VoidUnleashing)) return 250;
            if (IsLevRouteActive() && HasVoidRevealInHand() &&
                card.IsCode(CardId.ElShaddollFusion)) return 225;
            if (card.IsCode(CardId.ShaddollSchism) && !Bot.HasInHandOrInSpellZone(CardId.ShaddollSchism)) return 120;
            return ShaddollSearchScore(card);
        }

        private int WendiSummonScore(ClientCard card)
        {
            if (Duel.Player == 1 && IsMainPhase() && Bot.HasInHand(CardId.DracotailFaimena) &&
                Bot.HasInExtra(CardId.ElShaddollWinda) && !FunctionalBoard() &&
                !Bot.Hand.Concat(Bot.GetMonsters()).Any(IsShaddollMonster))
            {
                if (card.IsCode(CardId.ShaddollSquamata) && !EffectUsed(card.Id)) return 520;
                if (card.IsCode(CardId.ShaddollDragon) && !EffectUsed(card.Id)) return 510;
            }
            bool engine = LiveMonster(CardId.ReeshaddollWendikuruhu);
            // If Schism needs the only copyable Flip in the GY, setting
            // Grysta would tie up its own fuel. Keep a standalone removal
            // instead and let Schism use Wendi + a DARK for Winda.
            if (!engine && Duel.Player == 0 && IsLevRouteActive() &&
                card.IsCode(CardId.ShaddollSquamata) && Bot.HasInHandOrInSpellZone(CardId.ShaddollSchism) &&
                Bot.HasInExtra(CardId.ElShaddollWinda) && Bot.Graveyard.Any(c => c.IsCode(CardId.ReeshaddollWendi)) &&
                Bot.Graveyard.Any(c => c.IsMonster() && c.HasAttribute(CardAttribute.Dark)) &&
                !Bot.Graveyard.Any(c => c.HasType(CardType.Flip) && IsShaddollMonster(c) &&
                    !c.IsCode(CardId.ReeshaddollWendi, CardId.TohushaddollGrysta)))
                return 380;
            // Wendi resolves before the earlier Squamata link. Reserve the
            // last Grysta in Deck for the send, with Squamata as flip fuel.
            if (!engine && Duel.Player == 0 && card.IsCode(CardId.ShaddollSquamata) &&
                Duel.SolvingChainIndex > 1 && Bot.GetCardCountInDeck(CardId.TohushaddollGrysta) == 1 &&
                !EffectUsed(CardId.TohushaddollGrysta) && Bot.HasInExtra(CardId.ReeshaddollWendikuruhu) &&
                Duel.CurrentChainInfo.Take(Duel.SolvingChainIndex - 1).Any(l => l.ActivatePlayer == 0 &&
                    l.IsActivateCode(CardId.ShaddollSquamata) && l.ActivateLocation == CardLocation.Grave))
                return 400;
            if (engine && !EffectUsed(CardId.NaelshaddollAriel) && !Bot.HasInHand(CardId.NaelshaddollAriel) && HasArielRecovery() &&
                card.IsCode(CardId.NaelshaddollAriel) && !Bot.GetMonsters().Any(c=>c.IsCode(card.Id)))
                return Bot.Banished.Any(c=>c.IsCode(CardId.TohushaddollGrysta)) && !HasGrystaBody() ? 360 : 270;
            if (card.IsCode(CardId.TohushaddollGrysta) && !HasGrystaBody() && (HasCopyFuel() || engine)) return 310;
            if (engine && card.IsCode(CardId.ShaddollSquamata) && Enemy.GetMonsterCount()>0) return 220;
            if (engine && card.IsCode(CardId.ShaddollDragon) && Enemy.GetFieldCount()>0) return 215;
            if (card.IsCode(CardId.NaelshaddollAriel) && HasArielRecovery()) return 195;
            // When rebuilding on their turn, value a useful defensive Flip
            // over a delayed draw. Check actual public targets for each effect.
            if (!engine && Duel.Player == 1 && !EffectUsed(card.Id) &&
                card.IsCode(CardId.ShaddollDragon, CardId.ShaddollSquamata))
            {
                bool bounce = card.IsCode(CardId.ShaddollDragon);
                int removal = Enemy.GetMonsters().Where(c => c.IsFaceup() && !PendingRemoval(c) &&
                    (IsBattleObstacle(c) || IsPersistentOpponentThreat(c) || Enemy.GetMonsterCount() >= 2) &&
                    CanApplyEffect(c, CardType.Monster, card.Id, bounce ? EffectUse.Bounce : EffectUse.Destroy, true))
                    .Select(c => bounce ? (IsExtraDeckMonster(c) ? 250 : 210) : 230)
                    .DefaultIfEmpty(0).Max();
                if (removal > 0) return removal;
            }
            if (card.IsCode(CardId.ShaddollBeast)) return Bot.Hand.Count<=2 ? 175 : 120;
            if (card.IsCode(CardId.ShaddollHedgehog)) return !Bot.HasInHandOrInSpellZone(CardId.ShaddollSchism) ? 180 : 130;
            if (card.IsCode(CardId.ShaddollDragon) && Enemy.GetFieldCount()>0) return 140;
            if (card.IsCode(CardId.ShaddollSquamata) && Enemy.GetMonsterCount()>0) return 145;
            return 20;
        }

        private int FlipUpScore(ClientCard card)
        {
            if (card.Controller != 0 || !card.IsFacedown() || !card.HasType(CardType.Flip) || EffectUsed(card.Id)) return -100;
            if (card.IsCode(CardId.TohushaddollGrysta)) return BestCopyEffectValue();
            return CopyEffectValue(card.Id);
        }

        private int FlipCopyScore(ClientCard card)
        {
            return CopyEffectValue(card.Id);
        }

        private int ResetFlipScore(ClientCard card)
        {
            return card.Controller == 0 ? FlipDownControlScore(card) : -10000;
        }

        private int GraveDisruptionScore(ClientCard card)
        {
            if (card == null || card.Controller != 1) return -1000;
            if (IsHandTrap(card)) return 0;
            int score = 100;
            if (IsShaddollMonster(card))
            {
                if (card.IsCode(CardId.TohushaddollGrysta)) return 1300;
                if (card.IsCode(CardId.ReeshaddollWendikuruhu, CardId.ReeshaddollWendi, CardId.ShaddollSquamata, CardId.ShaddollDragon, CardId.ShaddollBeast, CardId.NaelshaddollAriel)) return 950;
                return 650;
            }
            if (card.Controller == 1)
            {
                OpponentCapability capability = GetOpponentCapabilities(card);
                if ((capability & OpponentCapability.GraveInteraction) != 0) score += 300;
                if ((capability & OpponentCapability.Negate) != 0) score += 250;
                if ((capability & OpponentCapability.Recursion) != 0) score += 220;
                if ((capability & OpponentCapability.QuickInteraction) != 0) score += 100;
                // Rank what this card can do in the GY, separately from
                // effects printed on it that require an on-field activation.
                int grave = 0;
                foreach (string clause in Clauses(EffectText(card)))
                {
                    if (!GraveCost(clause) && !clause.Contains("this card is in the gy")) continue;
                    int payoff = clause.Contains("negate") ? 850 :
                        clause.Contains("special summon") ? 800 :
                        clause.Contains("instead") ? 650 :
                        clause.Contains("add ") || clause.Contains("send ") ? 600 : 350;
                    grave = Math.Max(grave, payoff);
                }
                score += grave;
            }
            if (card.IsMonster()) score += 25;
            if (card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)) score += 20;
            return score + card.Level;
        }

        private static string PublicText(int id)
        {
            NamedCard data = id > 0 ? NamedCard.Get(id) : null;
            return data == null ? string.Empty : (data.Description ?? string.Empty).ToLowerInvariant();
        }

        private static bool DrawsOnSummon(string text, CardLocation source)
        {
            foreach (string clause in Clauses(text))
            {
                if (!clause.Contains("each time your opponent") || !clause.Contains("special summons") ||
                    !clause.Contains("draw 1 card")) continue;
                if (clause.Contains("from the hand") && (source & CardLocation.Hand) == 0) continue;
                if (clause.Contains("from the deck") && (source & (CardLocation.Deck | CardLocation.Extra)) == 0) continue;
                return true;
            }
            return false;
        }

        private bool TemporaryFieldNegate(ChainInfo link)
        {
            return Clauses(EffectText(link.RelatedCard)).Any(t => t.Contains("negate") &&
                t.Contains("target") && t.Contains("end of this turn") && !t.Contains("destroy"));
        }

        private bool LimitsSpecialSummons(ClientCard card)
        {
            if (!card.IsFaceup() || card.IsDisabled()) return false;
            string t = EffectText(card);
            return t.Contains("special summon") && t.Contains("once per turn") &&
                (t.Contains("each player can only") || t.Contains("neither player can special summon more than"));
        }

        private string EffectText(ClientCard c)
        {
            return c == null || c.Data == null ? string.Empty : (c.Data.Description ?? string.Empty).ToLowerInvariant();
        }
        private int PointedMonsterCount(ClientCard link)
        {
            int zones = link.GetLinkedZones();
            int count = 0;
            for (int side = 0; side < 2; side++)
            {
                ClientCard[] monsters = Duel.Fields[link.Controller ^ side].MonsterZone;
                for (int slot = 0; slot < monsters.Length; slot++)
                    if (monsters[slot] != null && (zones & (1 << (16 * side + slot))) != 0)
                        count++;
            }
            return count;
        }

        private bool LikelyUnaffectedByActivatedEffect(ClientCard target, CardType sourceType, int originalLevel)
        {
            if (target == null || !target.IsFaceup() || target.IsDisabled()) return false;
            string text = EffectText(target).Replace('’', '\'');
            foreach (string sentence in text.Split(new[] { '.', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int start = sentence.IndexOf("unaffected by", StringComparison.Ordinal);
                if (start < 0) continue;
                string scope = sentence.Substring(start + "unaffected by".Length).Trim();
                // This is a conservative text heuristic, not a complete rules engine.
                // Do not interpret protection from own effects as opponent protection.
                if (scope.StartsWith("your own ") || scope.StartsWith("your card effects")) continue;
                // Protection clauses that grant an effect to another target are not self-immunity.
                string before = sentence.Substring(0, start).Trim();
                // A higher chain link may have filled or emptied the arrows since activation.
                if (target.HasType(CardType.Link) && text.Contains("number of monsters it points to"))
                {
                    string threshold = before.Trim(' ', '●', ':', '\t');
                    int required;
                    if (int.TryParse(threshold.TrimEnd('+'), out required))
                    {
                        int pointed = PointedMonsterCount(target);
                        if (threshold.EndsWith("+") ? pointed < required : pointed != required) continue;
                    }
                }
                if (before.Contains("target 1") || before.Contains("that target") || before.Contains("that face-up monster") || before.Contains("monsters you control") || before.Contains("in your monster zone")) continue;
                if (scope.StartsWith("other cards' effects") || scope.StartsWith("other card effects") ||
                    scope.StartsWith("card effects") || scope.StartsWith("your opponent's card effects") ||
                    scope.StartsWith("activated card effects") || scope.StartsWith("your opponent's activated card effects")) return true;
                bool spell = (sourceType & CardType.Spell) != 0;
                bool trap = (sourceType & CardType.Trap) != 0;
                bool monster = (sourceType & CardType.Monster) != 0;
                string prefix = scope.StartsWith("your opponent's ") ? scope.Substring("your opponent's ".Length) : scope;
                if (prefix == "activated effects") return true;
                if ((spell || trap) && (prefix.StartsWith("activated spell/trap effects") ||
                    prefix.StartsWith("spell/trap effects") || prefix.StartsWith("spell and trap effects") ||
                    prefix.StartsWith("activated spell and trap effects"))) return true;
                if (spell && (prefix.StartsWith("spell effects") || prefix.StartsWith("activated spell effects"))) return true;
                if (trap && (prefix.StartsWith("trap effects") || prefix.StartsWith("activated trap effects"))) return true;
                if (monster && (prefix.StartsWith("monster effects") || prefix.StartsWith("activated monster effects"))) return true;
                if (monster && originalLevel > 0 && originalLevel < target.Level &&
                    (scope.Contains("activated effects of your opponent's monsters whose original levels/ranks are lower than this card's level") ||
                     scope.Contains("activated effects of monsters whose original levels/ranks are lower than this card's level"))) return true;
            }
            return false;
        }
        private bool CanCreditSchismRemoval(ClientCard target)
        {
            return target != null && target.Controller == 1 && target.IsFaceup() &&
                CanApplyEffect(target, CardType.Trap, CardId.ShaddollSchism, EffectUse.Send, false);
        }
        private int SchismRemovalScore(ClientCard target)
        {
            return CanCreditSchismRemoval(target) ? RemovalScore(target) : -10000;
        }
        private bool HasBattleImmunity(ClientCard c)
        {
            if (c == null || !c.IsFaceup() || c.IsDisabled()) return false;
            string t=EffectText(c);
            return t.Contains("cannot be destroyed by battle") || t.Contains("cannot be destroyed by card effects or battle") || t.Contains("cannot be destroyed by battle or card effects");
        }
        private bool HasDamageReflection(ClientCard c)
        {
            if (c == null || !c.IsFaceup() || c.IsDisabled()) return false;
            string t=EffectText(c);
            return t.Contains("your opponent takes any battle damage") || t.Contains("your opponent takes the battle damage") ||
                t.Contains("your opponent takes all battle damage") || t.Contains("your opponent takes double any battle damage") ||
                t.Contains("inflict damage to your opponent equal to that attacking monster");
        }
        private static bool MatchesQuotedName(string clause, ClientCard card)
        {
            int start = clause.IndexOf('"');
            int end = start < 0 ? -1 : clause.IndexOf('"', start + 1);
            return end < 0 || (card.Name ?? string.Empty).IndexOf(
                clause.Substring(start + 1, end - start - 1), StringComparison.OrdinalIgnoreCase) >= 0;
        }
        private bool ReflectedBattle(ClientCard defender)
        {
            if (defender == null || !defender.IsFaceup()) return false;
            if (HasDamageReflection(defender))
            {
                if (!EffectText(defender).Contains("if this card is equipped with an equip card") ||
                    defender.EquipCards.Count != 0) return true;
            }
            return Enemy.GetSpells().Any(c => HasDamageReflection(c) &&
                Clauses(EffectText(c)).Any(t => t.Contains("damage") && MatchesQuotedName(t, defender)));
        }
        private bool IsBattleObstacle(ClientCard c)
        {
            return c != null && c.Controller==1 && c.IsFaceup() && (HasBattleImmunity(c) || ReflectedBattle(c));
        }
        private bool CanClearByOrdinaryBattle(ClientCard target)
        {
            if (target == null || !target.IsFaceup() || IsBattleObstacle(target)) return false;
            return Bot.GetMonsters().Any(a=>a.IsFaceup() && a.IsAttack() && a.Attack > target.GetDefensePower() &&
                !Clauses(EffectText(target)).Any(t => t.Contains("battles") &&
                    (t.Contains("destroy") || t.Contains("banish"))));
        }
        private int RemovalScore(ClientCard c)
        {
            if (c == null || c.Controller != 1 || PendingRemoval(c)) return -10000;
            if (c.Location == CardLocation.SpellZone && c.IsFacedown())
            {
                // Only public reveals establish a set card's identity. Prefer an
                // unknown set over situational support, but keep known disruption.
                int id = KnownOpponentSetId(c);
                if (id == 0) return 180;
                string text = PublicText(id);
                if (text.Length == 0) return 180;
                if (Clauses(text).Any(t => !GraveCost(t) && (t.Contains("negate") ||
                    t.Contains("destroy") || t.Contains("banish") || t.Contains("your opponent cannot"))))
                    return 400;
                return 80;
            }
            int score = Math.Max(0, OpponentThreatScore(c));
            if (c.IsMonster() && c.IsFaceup())
            {
                if (IsBattleObstacle(c)) score += 1000;
                string t = EffectText(c);
                if (!c.IsDisabled() && (t.Contains("tribute this card; special summon") || t.Contains("tribute this card: special summon"))) score += 700;
                if (t.Contains("banish this card from your gy") || t.Contains("if this card is sent to the gy")) score -= 180;
                if (Duel.Player==0 && CanClearByOrdinaryBattle(c)) score -= 450;
            }
            if (EnemyNegateCanAnswer(c,null,CardType.Monster,true) && FlipEngineLive()) score += 900;
            if (HasDamageReflection(c)) score += 900;
            if (c.IsFaceup() && !c.IsDisabled() && Clauses(EffectText(c)).Any(t =>
                !GraveCost(t) && !HandCost(t) && (t.Contains("fusion summon 1") ||
                (t.Contains("quick effect") && t.Contains("face-down") && t.Contains("face-up defense")))))
                score += 650;
            if (c.IsFacedown()) score += 180;
            return score;
        }
        public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
        {
            if (attacker == null || defender == null) return false;
            int knownId = KnownOpponentSetId(defender);
            if (knownId != 0 && FlipEngineLive())
            {
                NamedCard known=NamedCard.Get(knownId);
                string t=known==null?"":(known.Description??"").ToLowerInvariant();
                if(defender.HasType(CardType.Flip) || t.Contains("flipped face-up") || t.Contains("flipped face up") || t.Contains("flip:"))
                {
                    TraceDecision("HOLD","battle: do not re-enable a known opposing flip trigger");
                    return false;
                }
            }
            // A face-down engine can trigger even when its battle stats are low.
            // Avoid risking the control board for insignificant damage/removal.
            bool enemyFlipBounce = Enemy.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() &&
                Clauses(EffectText(c)).Any(t => t.Contains("quick effect") && t.Contains("face-down") &&
                    t.Contains("face-up defense"))) && Enemy.Graveyard.Any(c =>
                Clauses(EffectText(c)).Any(t => t.StartsWith("flip:") && t.Contains("return") && t.Contains("hand")));
            if (enemyFlipBounce && defender.IsFacedown() && (attacker.HasType(CardType.Fusion) || ControlEngineValue(attacker)>100))
            {
                TraceDecision("BATTLE", "hold engine against live flip-bounce window");
                return false;
            }
            bool effectRemoval = attacker.IsCode(CardId.ElShaddollConstruct) && !attacker.IsDisabled() && defender.IsSpecialSummoned &&
                !HasLiveEnemyNegate(attacker,CardType.Monster,attacker.IsSpecialSummoned) &&
                CanApplyEffect(defender,CardType.Monster,attacker.Id,EffectUse.Destroy,false);
            if (!effectRemoval && (ReflectedBattle(defender) || HasBattleImmunity(defender)))
            {
                TraceDecision("BATTLE", "reject " + attacker.Id + " -> " + defender.Id + " (reflection/immunity)");
                return false;
            }
            if (!base.OnPreBattleBetween(attacker, defender)) return false;
            if (effectRemoval) attacker.RealPower = Math.Max(attacker.RealPower, defender.RealPower + 1);
            return true;
        }
        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers,IList<ClientCard> defenders)
        {
            if (defenders.Count != 0) return null; // engine calls our OnSelectAttackTarget for each attacker
            ClientCard direct=attackers.Where(a=>a.CanDirectAttack && !_schismBodies.Contains(a) && a.Attack>0)
                .OrderByDescending(a=>a.Attack).FirstOrDefault();
            if (direct!=null) return AI.Attack(direct,null);
            if (Duel.BattlePhase.CanMainPhaseTwo) return AI.ToMainPhase2();
            if (Duel.BattlePhase.CanEndPhase) return AI.ToEndPhase();
            return null; // unavoidable engine fallback only when no legal phase exit
        }
        public override bool OnSelectBattleReplay()
        {
            ClientCard attacker=Bot.BattlingMonster;
            if (attacker==null) return false;
            IList<ClientCard> defenders=Enemy.GetMonsters();
            if (defenders.Count==0) return !_schismBodies.Contains(attacker);
            return base.OnSelectBattleReplay();
        }
        public override bool OnSelectBattleDirectAttack(ClientCard attacker,bool preselectedAnswer)
        {
            return preselectedAnswer && (attacker==null || !_schismBodies.Contains(attacker));
        }
        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker,IList<ClientCard> defenders)
        {
            // No direct attack from a Schism-created monster; engine flag remains authoritative.
            foreach(ClientCard defender in defenders.OrderByDescending(CriticalBlocker).ThenByDescending(c=>c.IsFaceup() ? OpponentThreatScore(c) : 0))
            {
                attacker.RealPower=attacker.GetAttackPower(); defender.RealPower=defender.GetDefensePower();
                if (!OnPreBattleBetween(attacker,defender)) continue;
                if (attacker.RealPower>defender.RealPower || (attacker.RealPower==defender.RealPower && defender.IsAttack() && !ShouldPreserveMonster(attacker)))
                    return AI.Attack(attacker,defender);
            }
            if (attacker.CanDirectAttack && !_schismBodies.Contains(attacker)) return AI.Attack(attacker,null);
            return null;
        }
        // Read separate English effect clauses. Keep timing, cost and
        // resolution together so a hand cost cannot qualify a field search.
        private static IEnumerable<string> Clauses(string text)
        {
            foreach (string part in text.Replace('’', (char)39).Split(new[] { '.', '\n', '\r' },
                StringSplitOptions.RemoveEmptyEntries))
            {
                string clause = part.Trim();
                if (clause.Length != 0) yield return clause;
            }
        }

        private static bool GraveCost(string clause)
        {
            return clause.Contains("banish this card from your gy") ||
                clause.Contains("this card is in your gy") || clause.Contains("this card in your gy") ||
                clause.Contains("if this card is sent to the gy") || clause.Contains("if this card is sent from");
        }

        private static bool HandCost(string clause)
        {
            return clause.Contains("this card is in your hand") || clause.Contains("this card from your hand") ||
                clause.Contains("discard this card") || clause.Contains("special summon this card (from your hand)");
        }

        private bool SpentFieldClause(ClientCard card, string text, string clause, int slot)
        {
            // Some scripts use a generic description. Never infer that a
            // different effect was spent when there is no matching index.
            if (!text.Contains("once per turn")) return false;
            if (text.Contains("you can only use") || text.Contains("you can only activate"))
                return _usedEnemyFieldEffects.Contains(Util.GetStringId(card.Id, slot));
            HashSet<int> uses;
            return clause.Contains("once per turn") && _fieldActivations.TryGetValue(card, out uses) &&
                uses.Contains(Util.GetStringId(card.Id, slot));
        }

        private static bool CanPayVisibleCost(ClientCard card, string clause)
        {
            int end = clause.IndexOf(';');
            if (end < 0) return true;
            string cost = clause.Substring(0, end);
            if (cost.Contains("detach 1 material") && card.OverlayCount < 1) return false;
            if (cost.Contains("detach 2 materials") && card.OverlayCount < 2) return false;
            if (cost.Contains("detach 3 materials") && card.OverlayCount < 3) return false;
            return true;
        }

        private bool CanAnswerGraveTrigger(ClientCard card)
        {
            if (card == null || !card.IsFaceup() || card.IsDisabled() || PendingNegation(card)) return false;
            string text = EffectText(card);
            int slot = 0;
            foreach (string clause in Clauses(text))
            {
                if (!clause.Contains(":") && !clause.Contains(";")) continue;
                if (SpentFieldClause(card, text, clause, slot++)) continue;
                if (!clause.Contains("when ") || !clause.Contains("activat") ||
                    !(clause.Contains("negate the activation") || clause.Contains("negate that effect")) ||
                    !(clause.Contains("in the gy") || clause.Contains("hand or gy") ||
                      clause.Contains("in the graveyard") || clause.Contains("hand or graveyard")) ||
                    clause.Contains("in your gy") || HandCost(clause)) continue;
                if (!CanPayVisibleCost(card, clause)) continue;
                return true;
            }
            return false;
        }

        private bool TryFieldValue(ClientCard card, out int value)
        {
            value = -1;
            string text = EffectText(card);
            bool understood = false;
            int slot = 0;
            foreach (string clause in Clauses(text))
            {
                if (clause.StartsWith("you can only ") || clause.StartsWith("this card's name becomes") ||
                    clause.StartsWith("must first be ") || clause.StartsWith("must be ") ||
                    clause.StartsWith("you can special summon this card (from your hand)")) continue;
                if (!clause.Contains(":") && !clause.Contains(";"))
                {
                    // Keep the normal threat evaluation for continuous effects,
                    // protection, restrictions and unrecognized templates.
                    if (clause.Contains("cannot") || clause.Contains("neither player") ||
                        clause.Contains("your opponent") || clause.Contains("while ") ||
                        clause.Contains("gains ") || clause.Contains("instead")) return false;
                    continue;
                }
                int index = slot++;
                understood = true;
                string condition = clause.Split(':', ';')[0];
                if (HandCost(clause) || GraveCost(clause) ||
                    condition.Contains("this card is added to your hand") ||
                    (condition.Contains("this card is") && condition.Contains("summoned")) ||
                    condition.Contains("this card was summoned") || clause.StartsWith("flip:") ||
                    SpentFieldClause(card, text, clause, index)) continue;

                if (!CanPayVisibleCost(card, clause)) continue;
                if (clause.Contains("fusion summon") && !clause.Contains("fusion summoned"))
                    value = Math.Max(value, Duel.Player == 1 && IsMainPhase() ? 950 : 100);
                else if (condition.Contains("damage calculation") || condition.Contains("damage step"))
                {
                    if (Duel.Phase < DuelPhase.Main2 && Bot.GetMonsterCount() > 0)
                        value = Math.Max(value, 250);
                }
                else if (clause.Contains("negate") || clause.Contains("destroy") || clause.Contains("banish") ||
                    clause.Contains("return") || clause.Contains("special summon") || clause.Contains("add 1") ||
                    clause.Contains("draw "))
                {
                    // Assess this clause alone, without importing a separate
                    // hand or GY effect as a second field interruption.
                    int payoff = clause.Contains("negate") ? 1050 :
                        clause.Contains("destroy") || clause.Contains("banish") || clause.Contains("return") ? 850 :
                        clause.Contains("special summon") ? 750 : 450;
                    if (!clause.Contains("quick effect") && !clause.Contains("during either player's turn") &&
                        Duel.Player != 1) payoff /= 2;
                    value = Math.Max(value, payoff);
                }
                else return false;
            }
            return understood;
        }

        private int ApkalloneNegateScore(ClientCard card)
        {
            int score = OpponentThreatScore(card);
            if (card == null || card.Controller != 1 || !card.IsFaceup() || card.IsDisabled() || PendingRemoval(card) || PendingNegation(card)) return -10000;
            if (card.IsMonster() && !card.HasType(CardType.Effect)) return -10000;
            if (!CanApplyEffect(card, CardType.Monster, CardId.ElShaddollApkallone, EffectUse.Negate, true)) return -10000;
            if (EnemyNegateCanAnswer(card,null,CardType.Monster,true) && FlipEngineLive()) score += 1050;
            if (HasDamageReflection(card)) score += 1600;
            if (HasBattleImmunity(card)) score += 450;
            // Do not inflate the value of summoning Apkallone mid-chain.
            // Its on-summon trigger cannot join that chain. Only an offered
            // target on the current activation can still stop its lower link.
            if (CanNegatePendingMonster(card)) return score;
            int fieldValue;
            if (card.IsMonster() && !HasDamageReflection(card) && !CriticalBlocker(card) &&
                TryFieldValue(card, out fieldValue)) return fieldValue;
            if (card.IsMonster() && _fieldActivations.ContainsKey(card))
            {
                OpponentCapability relevant = OpponentCapability.Floodgate | OpponentCapability.Protection;
                if (!EffectText(card).Contains("this card is in your hand (quick effect)"))
                    relevant |= OpponentCapability.QuickInteraction;
                if ((GetOpponentCapabilities(card) & relevant) == 0) score -= 500;
            }
            if (card.IsMonster() && EffectText(card).Contains("banish this card from your gy") &&
                !EffectText(card).Contains("(quick effect)")) score -= 350;
            // Continuous effects and battle triggers remain relevant even after an ignition search.
            if ((card.IsSpell() || card.IsTrap()) && (GetOpponentCapabilities(card) & OpponentCapability.Recursion) != 0)
                score += 200;
            return score;
        }

        private int OpponentThreatScore(ClientCard card)
        {
            if (card == null || card.Controller != 1)
                return -1000;
            if (!card.IsFaceup() || card.IsDisabled())
                return -500;

            if (EffectText(card).Contains("you win the duel")) return 2000;
            int fieldValue;
            if (card.IsMonster() && !HasDamageReflection(card) && !CriticalBlocker(card) &&
                !CanNegatePendingMonster(card) && TryFieldValue(card, out fieldValue))
                return Math.Max(0, fieldValue);
            OpponentCapability capability = GetOpponentCapabilities(card);
            int score = 100;
            if ((capability & OpponentCapability.Negate) != 0) score += 350;
            if ((capability & OpponentCapability.Removal) != 0) score += 220;
            if ((capability & OpponentCapability.Recursion) != 0) score += 220;
            if ((capability & OpponentCapability.Protection) != 0) score += 180;
            if ((capability & OpponentCapability.Floodgate) != 0) score += 450;
            if ((capability & OpponentCapability.QuickInteraction) != 0) score += 140;
            if ((capability & OpponentCapability.GraveInteraction) != 0) score += 80;
            if ((capability & OpponentCapability.RepeatableEngine) != 0) score += 350;
            if ((capability & OpponentCapability.AdvantageEngine) != 0) score += 120;
            if (card.HasType(CardType.Continuous | CardType.Field)) score += 200;
            if (HasDamageReflection(card)) score += 1200;
            if (card.IsMonster() && (EffectText(card).Contains("tribute this card; special summon") || EffectText(card).Contains("tribute this card: special summon"))) score += 500;
            if (card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link))
                score += 220;
            if (card.IsMonster())
            {
                score += Math.Max(0, card.Attack) / 40;
                score += Math.Max(0, card.Defense) / 80;
            }
            return score;
        }

        private OpponentCapability GetOpponentCapabilities(ClientCard card)
        {
            if (card == null || card.Data == null)
                return OpponentCapability.None;

            string text = (card.Data.Description ?? string.Empty).ToLowerInvariant();
            OpponentCapability capability = OpponentCapability.None;
            if (text.Contains("negate the activation") || text.Contains("negate that effect") ||
                text.Contains("negate the effect") || text.Contains("negate its effect") ||
                text.Contains("negate its effects") || text.Contains("negate their effect") ||
                text.Contains("negate their effects"))
                capability |= OpponentCapability.Negate;
            if (text.Contains("banish it") || text.Contains("banish that") ||
                text.Contains("banish them") ||
                text.Contains("destroy it") || text.Contains("destroy that") ||
                text.Contains("destroy those") || text.Contains("attach it to this card") ||
                text.Contains("attach that card to this card") ||
                text.Contains("send it to the gy") || text.Contains("send that target to the gy") ||
                text.Contains("return it to the hand") || text.Contains("return that target to the hand") ||
                text.Contains("shuffle it into the deck") || text.Contains("shuffle that target into the deck"))
                capability |= OpponentCapability.Removal;
            if (text.Contains("special summon") &&
                (text.Contains("from your gy") || text.Contains("from the gy") ||
                 text.Contains("hand or gy") || text.Contains("deck, and/or gy")))
                capability |= OpponentCapability.Recursion;
            if (text.Contains("cannot be destroyed") || text.Contains("unaffected by") ||
                text.Contains("cannot target") || text.Contains("cannot be targeted"))
                capability |= OpponentCapability.Protection;
            if (ReadEngineBlock(card)!=EngineBlock.None || LimitsSpecialSummons(card) || text.Contains("your opponent cannot special summon") ||
                text.Contains("neither player can special summon") ||
                text.Contains("your opponent can only special summon") ||
                text.Contains("neither player can activate"))
                capability |= OpponentCapability.Floodgate;
            if (text.Contains("(quick effect)") || text.Contains("during either player's turn"))
                capability |= OpponentCapability.QuickInteraction;
            if (text.Contains("from your gy") || text.Contains("from the gy") ||
                text.Contains("banish this card from your gy"))
                capability |= OpponentCapability.GraveInteraction;
            if (text.Contains("add it to your hand") || text.Contains("add 1 ") ||
                text.Contains("draw 1 card"))
                capability |= OpponentCapability.AdvantageEngine;
            bool persistentCard = card.IsMonster() ||
                card.HasType(CardType.Continuous | CardType.Field);
            if (persistentCard &&
                text.Contains("once per turn") &&
                (capability & (OpponentCapability.Negate | OpponentCapability.Removal |
                    OpponentCapability.Recursion | OpponentCapability.Protection |
                    OpponentCapability.AdvantageEngine)) != 0)
                capability |= OpponentCapability.RepeatableEngine;
            return capability;
        }

        // A Fusion chosen now will trigger on the next chain. A lower
        // link, even a very dangerous one, resolves before that trigger.
        private int FutureApkalloneScore(ClientCard card)
        {
            if (EffectUsed(CardId.ElShaddollApkallone + 1) || !IsPersistentOpponentThreat(card))
                return -10000;
            if (CanNegatePendingMonster(card) && !CriticalBlocker(card) && !ReflectedBattle(card))
                return -1;
            return ApkalloneNegateScore(card);
        }

        private bool PreferEarlyWinda()
        {
            return Duel.Player == 1 && IsMainPhase() && !FunctionalWinda() && !HasCriticalBlocker() &&
                !HasUrgentPersistentSpellTrapEngine() &&
                (HasPendingEnemySummon() || (_opponentSpecialSummonsThisTurn <= 1 &&
                 !Enemy.GetMonsters().Any(c => FutureApkalloneScore(c) >= 750 &&
                    (ReflectedBattle(c) || (GetOpponentCapabilities(c) &
                     (OpponentCapability.Negate | OpponentCapability.Removal | OpponentCapability.Floodgate)) != 0))));
        }

        private int BestFutureApkalloneScore()
        {
            return Enemy.GetMonsters().Concat(Enemy.GetSpells())
                .Select(FutureApkalloneScore)
                .DefaultIfEmpty(-1000)
                .Max();
        }

        private bool IsPersistentOpponentThreat(ClientCard card)
        {
            if (card == null || card.Controller != 1 ||
                !card.IsFaceup() || card.IsDisabled())
                return false;
            if (card.IsMonster())
                return true;
            return card.HasType(CardType.Continuous | CardType.Field |
                CardType.Equip | CardType.Pendulum);
        }

        private bool HasUrgentPersistentSpellTrapEngine()
        {
            return Enemy.GetSpells().Any(c =>
                IsPersistentOpponentThreat(c) && (CriticalBlocker(c) || OpponentThreatScore(c) >= 800));
        }

        private bool IsOrderableGraveTrigger(ClientCard card)
        {
            return card != null && (ShaddollMainMonsterIds.Contains(card.Id) ||
                card.IsCode(CardId.TohushaddollGrysta,
                    CardId.ElShaddollConstruct,
                    CardId.ElShaddollApkallone,
                    CardId.ReeshaddollWendikuruhu,
                    CardId.ElShaddollWinda,
                    CardId.ElShaddollShekhinaga,
                    CardId.ElShaddollAnoyatyllis,
                    CardId.InfernoidEvil,
                    CardId.TearlamentsScheiren));
        }

        private bool CanUseOrderedGraveTrigger(ClientCard card)
        {
            return _preferredGraveTrigger == null ||
                card == _preferredGraveTrigger;
        }

        private int ProtectedGraveTriggerScore(ClientCard card)
        {
            // Simultaneous grave triggers are placed from the most important
            // effect first. The final, lower-value link is the only activation
            // a direct-response grave negate can chain to.
            if (!_incompatibleExtraSummoned && card.IsCode(CardId.TohushaddollGrysta) && HasFusionResources(true)) return 1000;
            if (card.IsCode(CardId.ShaddollHedgehog) &&
                !Bot.HasInHand(CardId.ReeshaddollWendi)) return 940;
            if (card.IsCode(CardId.ElShaddollApkallone)) return 920;
            if (card.IsCode(CardId.InfernoidEvil) &&
                Bot.HasInDeck(CardId.VoidUnleashing)) return 900;
            if (card.IsCode(CardId.ReeshaddollWendi) && Bot.GetMonsterCount() < 5) return 880;
            if (card.IsCode(CardId.ShaddollSquamata) && HasShaddollSendTarget()) return 840;
            if (card.IsCode(CardId.ElShaddollConstruct) && HasRecoverableSpellTrap()) return 810;
            if (card.IsCode(CardId.ReeshaddollWendikuruhu)) return 780;
            if (card.IsCode(CardId.NaelshaddollAriel)) return 740;
            if (card.IsCode(CardId.ShaddollDragon)) return 700;
            if (card.IsCode(CardId.TearlamentsScheiren)) return 680;
            if (card.IsCode(CardId.ElShaddollWinda,
                CardId.ElShaddollShekhinaga, CardId.ElShaddollAnoyatyllis)) return 650;
            if (card.IsCode(CardId.ShaddollBeast)) return 500;
            return 600;
        }

        private bool RebuildLostLock()
        {
            return _lostWinda && Duel.Player == 1 && IsMainPhase() && !FunctionalWinda() &&
                Bot.HasInExtra(CardId.ElShaddollWinda) && HasSchismWindaResources() &&
                !HasUrgentPersistentSpellTrapEngine();
        }

        private bool ShouldEstablishWindaBeforeFirstSummon()
        {
            if (Duel.Player != 1 ||
                _opponentSpecialSummonsThisTurn != 0 ||
                FunctionalWinda() ||
                !Bot.HasInExtra(CardId.ElShaddollWinda) ||
                !Bot.HasInSpellZone(CardId.ShaddollSchism) ||
                !HasSchismWindaResources())
                return false;
            // Winda only counts Special Summons made while this copy is face-up.
            // Waiting for the first body still permits the Synchro/Xyz
            // summon that the lock was meant to prevent. Its own destruction
            // protection makes the pre-summon lock worthwhile even when the
            // full Wendikuruhu + Flip protection shell was interrupted.
            return !HasUrgentPersistentSpellTrapEngine();
        }

        private bool ShouldUseSchismMaterialRemovalWindow()
        {
            if (Duel.Player != 1 || _opponentSpecialSummonsThisTurn != 1 ||
                FunctionalWinda() || !Bot.HasInSpellZone(CardId.ShaddollSchism) ||
                !HasSchismFusionResources() || HasUrgentPersistentSpellTrapEngine())
                return false;
            return Enemy.GetMonsters().Any(target => CanCreditSchismRemoval(target) &&
                Bot.ExtraDeck.Any(fusion => ShaddollFusionIds.Contains(fusion.Id) &&
                    fusion.Attribute != 0 && (target.Attribute & fusion.Attribute) != 0));
        }

        private bool ShouldLeadWithElFusion()
        {
            if (Duel.Player != 1 || FunctionalWinda() ||
                ShouldEstablishWindaBeforeFirstSummon() ||
                ShouldUseSchismMaterialRemovalWindow() ||
                Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() &&
                    c.IsCode(CardId.ElShaddollApkallone)))
                return false;
            bool readyElFusion = Bot.GetSpells().Any(c =>
                c.IsCode(CardId.ElShaddollFusion) && c.IsFacedown());
            return readyElFusion && CanActivateElShaddollFusionNow() &&
                Bot.HasInExtra(CardId.ElShaddollApkallone) &&
                BestFutureApkalloneScore() >= 750;
        }

        private int RevivalScore(ClientCard card)
        {
            if (card.IsCode(CardId.ReeshaddollWendikuruhu) && !LiveMonster(CardId.ReeshaddollWendikuruhu)) return 400;
            if (card.IsCode(CardId.TohushaddollGrysta) && !HasGrystaBody() && HasCopyFuel()) return 330;
            if (card.IsCode(CardId.NaelshaddollAriel) && HasArielRecovery()) return 255;
            if (card.IsCode(CardId.ElShaddollWinda) && !FunctionalWinda()) return 225;
            if (card.IsCode(CardId.ElShaddollMeshachrer)) return 205;
            if (card.IsCode(CardId.ElShaddollConstruct)) return 190;
            if (card.IsCode(CardId.ElShaddollApkallone)) return 170;
            if (_voidDiscardedMonsterId != 0 && card.IsCode(_voidDiscardedMonsterId) && IsShaddollMonster(card)) return 160;
            return card.HasType(CardType.Flip) ? 110 + Math.Max(0, CopyEffectValue(card.Id))/3 : 10;
        }

        private int ArielRevivalScore(ClientCard card)
        {
            if (card.IsCode(CardId.TohushaddollGrysta) && !HasGrystaBody() && HasCopyFuel() &&
                Bot.GetMonsters().Any(c => c.IsFacedown() && c.IsCode(CardId.ShaddollSquamata)))
                return 480;
            // On the Lev line, Wendi in the GY also enables Grysta. Keep
            // Squamata for Wendikuruhu's interruption when both are offered.
            if (card.IsCode(CardId.ShaddollSquamata) && Duel.Player == 0 &&
                _levRouteStage == LevRouteStage.WendikuruhuSummoned &&
                LiveLev() && LiveMonster(CardId.ReeshaddollWendikuruhu)) return 460;
            if (card.IsCode(CardId.TohushaddollGrysta) && !HasGrystaBody() && HasCopyFuel()) return 450;
            if (card.IsCode(CardId.ShaddollSquamata) && LiveMonster(CardId.ReeshaddollWendikuruhu)) return 380;
            if (card.IsCode(CardId.ShaddollSquamata) && Enemy.GetMonsterCount()>0) return 310;
            if (card.IsCode(CardId.ReeshaddollWendi) && Bot.GetMonsterCount()<4) return 290;
            if (card.IsCode(CardId.ShaddollDragon) && Enemy.GetFieldCount()>0) return 300;
            return RevivalScore(card);
        }

        private int ShaddollRecoveryScore(ClientCard card)
        {
            if (card.IsCode(CardId.ShaddollSchism)) return IsLiveSchism() || Bot.HasInHand(card.Id) ? 25 : 145;
            if (card.IsCode(CardId.ElShaddollFusion)) return Bot.HasInHandOrInSpellZone(card.Id) ? 45 : 120;
            if (card.IsCode(CardId.ShaddollFusion)) return Bot.HasInHand(card.Id) ? 35 : EnemyDeckFusionWindow() ? 150 : 110;
            if (card.IsCode(CardId.LevShaddollFusion)) return LiveLev() || Bot.HasInHand(CardId.LevShaddollFusion) ? 5 : 105;
            return ShaddollMonsterSearchScore(card);
        }

        private int SpellTrapRecoveryScore(ClientCard card)
        {
            if (IsLevRouteActive() && Bot.HasInMonstersZone(CardId.ReeshaddollWendikuruhu) &&
                Bot.HasInHandOrInSpellZone(CardId.ShaddollSchism) &&
                card.IsCode(CardId.ElShaddollFusion)) return 250;
            if (card.IsCode(CardId.ShaddollSchism)) return !IsLiveSchism() && !Bot.HasInHand(card.Id) ? 145 : 25;
            if (card.IsCode(CardId.ReshShaddollIncarnation)) return Bot.HasInHandOrInSpellZone(card.Id) ? 45 : 118;
            if (card.IsCode(CardId.ElShaddollFusion)) return Bot.HasInHandOrInSpellZone(card.Id) ? 45 : 115;
            if (card.IsCode(CardId.ShaddollFusion)) return Bot.HasInHand(card.Id) ? 35 : EnemyDeckFusionWindow() ? 150 : 110;
            if (card.IsCode(CardId.LevShaddollFusion)) return LiveLev() || Bot.HasInHand(CardId.LevShaddollFusion) ? 5 : 105;
            return 20;
        }

        private bool MarkUsed(int effectId)
        {
            if (_usedEffects.Contains(effectId))
                return false;
            _usedEffects.Add(effectId);
            return true;
        }

        private bool EffectUsed(int effectId)
        {
            return _usedEffects.Contains(effectId);
        }

        private bool CurrentOpponentChainIsCovered()
        {
            ChainInfo current = Duel.CurrentChainInfo.LastOrDefault(c=>c.ActivatePlayer==1);
            return current != null && object.ReferenceEquals(current, _coveredOpponentLink);
        }

        private void CoverCurrentOpponentChain()
        {
            _coveredOpponentLink = Duel.CurrentChainInfo.LastOrDefault(c=>c.ActivatePlayer==1);
        }

        private bool ShouldStopSpecialSummoning(CardLocation source)
        {
            if (!enemyResolvedEffectIdList.Any(id => DrawsOnSummon(PublicText(id), source)))
                return false;
            // A lone set after Knight was removed cannot interrupt. Allow
            // Deployment into Cartesia and its Fusion until a live board exists.
            if (InterruptedKnight() && (source == CardLocation.Deck || source == CardLocation.Extra)) return false;
            return FunctionalBoard() || _specialSummonsThisTurn >= 1;
        }

        private bool FunctionalBoard()
        {
            return FunctionalWinda() || (LiveMonster(CardId.ElShaddollShekhinaga) && Bot.Hand.Any(IsShaddollCard)) ||
                (LiveMonster(CardId.ReeshaddollWendikuruhu) && Bot.GetMonsters().Any(c=>c.IsFacedown() && c.HasType(CardType.Flip))) ||
                (SchismReady() && HasSchismFusionResources());
        }

        private int ControlBoardScore()
        {
            int score = 0;
            if (FunctionalWinda()) score += 110;
            if (SchismReady() && HasSchismFusionResources()) score += 65;
            if (Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() &&
                c.IsCode(CardId.ElShaddollShekhinaga)) && Bot.Hand.Any(IsShaddollCard)) score += 55;
            if (Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() &&
                c.IsCode(CardId.ReeshaddollWendikuruhu)) && Bot.GetMonsters().Any(c=>c.IsFacedown() && c.HasType(CardType.Flip))) score += 55;
            score += Math.Min(40, Bot.GetMonsters().Count(IsUsefulFacedownFlip) * 20);
            if (HasGrystaBody() && HasCopyFuel()) score += 40;
            if (FlipEngineLive() && HasGrystaBody() && HasCopyFuel()) score += 30;
            return score;
        }

        private bool HasSafeLethalOnBoard()
        {
            if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 || Enemy.LifePoints <= 0 ||
                Enemy.GetMonsterCount() > 0 || Enemy.GetSpellCount() > 0)
                return false;
            int availableAttack = Bot.GetMonsters()
                .Where(c => c.IsFaceup() && c.IsAttack() && !_schismBodies.Contains(c))
                .Sum(c => Math.Max(0, c.Attack));
            return availableAttack >= Enemy.LifePoints;
        }

        private bool ShouldPreserveMonster(ClientCard card)
        {
            if (card == null || card.Location != CardLocation.MonsterZone || !card.IsFaceup() || card.IsDisabled())
                return false;
            if (card.IsCode(CardId.ElShaddollWinda)) return true;
            if (card.IsCode(CardId.ReeshaddollWendikuruhu) && FlipEngineLive()) return true;
            if (card.IsCode(CardId.TohushaddollGrysta) && HasCopyFuel()) return true;
            return card.IsCode(CardId.ElShaddollShekhinaga) && Bot.Hand.Any(IsShaddollCard);
        }

        private bool IsUsefulFacedownFlip(ClientCard card)
        {
            return card != null && card.Controller == 0 && card.IsFacedown() &&
                card.HasType(CardType.Flip) && FlipUpScore(card) >= 90;
        }

        private bool FunctionalWinda()
        {
            return Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() &&
                c.IsCode(CardId.ElShaddollWinda));
        }

        private bool IsLevRouteActive()
        {
            return !_levStarterInterrupted && (EffectUsed(CardId.LevShaddollFusion) ||
                Bot.HasInSpellZone(CardId.LevShaddollFusion));
        }

        private bool PreserveConstructExtension()
        {
            return Duel.Player == 0 && IsLevRouteActive() && LiveMonster(CardId.ElShaddollConstruct) &&
                !Bot.GetMonsters().Any(EnemyThreatens) && FindControlPlan() != null;
        }

        private bool MustResolveLevMeshFirst()
        {
            // A negated starter can leave the route at Hold. In the open
            // Quick Effect window Mesh has not had its ignition menu yet.
            // At idle, never wait for a search omitted by the host.
            if (Card != null && Card.Location != CardLocation.Grave &&
                Duel.Player == 0 && IsMainPhase() && Duel.CurrentChain.Count == 0 &&
                Bot.Deck.Count > 1 && HasLiveMeshSearch() && HasUsefulMeshSearch() &&
                !Bot.GetMonsters().Any(EnemyThreatens) && !HasCriticalBlocker() &&
                (_planningMenu == null || _planningMenu.ActivableCards.Any(c =>
                    c.IsCode(CardId.ElShaddollMeshachrer) && c.Location == CardLocation.MonsterZone)))
                return true;
            // The Knight route has a quick-effect window before Mesh can
            // find Lev. Keep Mesh through that window unless threatened.
            return Duel.Player == 0 && LiveMonster(CardId.ElShaddollMeshachrer) &&
                (LiveLev() || (Duel.Turn == 1 && !Bot.GetMonsters().Any(EnemyThreatens) &&
                 (HasLiveMeshSearch() || Bot.HasInHand(CardId.LevShaddollFusion)))) &&
                !EffectUsed(CardId.LevShaddollFusion + 1) && CurrentPlan().Goal == RouteGoal.MeshRecovery;
        }

        private bool MustWaitForLevWendiSearch()
        {
            return Duel.Player == 0 && IsLevRouteActive() &&
                _waitingForLevWendi &&
                !Bot.HasInHand(CardId.ReeshaddollWendi);
        }

        private void AdvanceLevRoute(LevRouteStage stage)
        {
            if (stage > _levRouteStage)
            {
                _levRouteStage = stage;
                WindBot.Logger.DebugWriteLine("[Shaddoll/MILESTONE] " + stage);
            }
        }

        private bool CanStartLevPrimaryRoute()
        {
            if (_incompatibleExtraSummoned) return false;
            return Bot.HasInExtra(CardId.ElShaddollApkallone) &&
                (CanContinueLevThroughSquamata() || CanContinueLevThroughGrysta());
        }

        private bool CanContinueLevThroughSquamata()
        {
            if (_incompatibleExtraSummoned) return false;
            return !EffectUsed(CardId.ShaddollSquamata) &&
                !EffectUsed(CardId.TohushaddollGrysta) && !FunctionalWinda() &&
                (Bot.HasInDeck(CardId.ShaddollSquamata) || Bot.HasInHand(CardId.ShaddollSquamata)) &&
                Bot.HasInDeck(CardId.TohushaddollGrysta) &&
                Bot.HasInExtra(CardId.ElShaddollMeshachrer);
        }

        private bool CanContinueLevThroughGrysta()
        {
            if (_incompatibleExtraSummoned) return false;
            return !EffectUsed(CardId.TohushaddollGrysta) && !FunctionalWinda() &&
                Bot.HasInExtra(CardId.ElShaddollMeshachrer) &&
                (Bot.HasInDeck(CardId.TohushaddollGrysta) || Bot.HasInHand(CardId.TohushaddollGrysta)) &&
                (Bot.Graveyard.Concat(Bot.Hand).Concat(Bot.GetMonsters()).Any(c=>c.IsCode(CardId.ShaddollSquamata)) ||
                 Bot.Graveyard.Concat(Bot.Hand).Concat(Bot.GetMonsters()).Any(c=>c.IsMonster() && c.HasAttribute(CardAttribute.Dark) && !c.IsCode(CardId.ElShaddollApkallone)));
        }

        private bool HasVoidRevealInHand()
        {
            return VoidCanSearchNow();
        }

        private bool HasPreparedLevControlBoard()
        {
            return Bot.GetMonsters().Any(c => c.IsCode(CardId.ReeshaddollWendikuruhu)) &&
                Bot.GetMonsters().Any(c => c.IsCode(CardId.NaelshaddollAriel)) &&
                Bot.GetMonsters().Any(c => c.IsCode(CardId.ShaddollSquamata)) &&
                Bot.GetSpells().Any(c => c.IsCode(CardId.ShaddollSchism));
        }

        private bool CanCommitArmageddonMesh()
        {
            if (_incompatibleExtraSummoned) return false;
            return Duel.Player == 0 && _armageddonRouteStarted && !_armageddonMeshSummoned &&
                !IsLevRouteActive() && (Bot.HasInMonstersZone(CardId.ArmageddonKnight) || Bot.HasInMonstersZone(CardId.Mathematician)) &&
                Bot.Graveyard.Any(c => c.IsCode(CardId.ShaddollSquamata)) &&
                Bot.Graveyard.Any(c => c.IsCode(CardId.TohushaddollGrysta));
        }

        private bool IsArmageddonLevRoute()
        {
            if (_incompatibleExtraSummoned) return false;
            // Legacy name: now recognizes Mesh from any legal summoning route.
            return Duel.Player == 0 && LiveMonster(CardId.ElShaddollMeshachrer) &&
                (CurrentPlan().Goal == RouteGoal.MeshRecovery ||
                 (_armageddonMeshSummoned && (Bot.HasInHand(CardId.VoidUnleashing) ||
                  (Bot.HasInExtra(CardId.InfernoidEvil) && Bot.HasInDeck(CardId.VoidUnleashing)))));
        }

        private bool HasLevControlExtension()
        {
            return Bot.HasInHandOrInSpellZone(CardId.ElShaddollFusion) &&
                Bot.HasInExtra(CardId.ReeshaddollWendikuruhu) && !EffectUsed(CardId.ReeshaddollWendi) &&
                (Bot.HasInHand(CardId.ReeshaddollWendi) ||
                 (!EffectUsed(CardId.ShaddollHedgehog) && Bot.HasInDeck(CardId.ShaddollHedgehog) && Bot.HasInDeck(CardId.ReeshaddollWendi))) &&
                (LiveLev() || LiveMonster(CardId.ElShaddollConstruct));
        }

        private bool CanReachLevControlExtension()
        {
            return HasLevControlExtension() || CurrentPlan().Goal == RouteGoal.MeshRecovery ||
                CurrentPlan().Goal == RouteGoal.ConstructControl ||
                (LiveLev() && Bot.HasInHand(CardId.VoidUnleashing) && !EffectUsed(CardId.VoidUnleashing) &&
                 !EffectUsed(CardId.ReeshaddollWendi) && Bot.HasInExtra(CardId.ReeshaddollWendikuruhu) &&
                 (Bot.HasInHand(CardId.ReeshaddollWendi) || (!EffectUsed(CardId.ShaddollHedgehog) &&
                  Bot.HasInDeck(CardId.ShaddollHedgehog) && Bot.HasInDeck(CardId.ReeshaddollWendi))));
        }

        private bool HasImmediateFusionStarter()
        {
            return Bot.HasInHandOrInSpellZone(CardId.ShaddollFusion) ||
                Bot.HasInHandOrInSpellZone(CardId.ElShaddollFusion) ||
                Bot.HasInHandOrInSpellZone(CardId.LevShaddollFusion) ||
                (Bot.HasInHandOrInSpellZone(CardId.VoidUnleashing) && VoidCanSearchNow());
        }

        private bool HasFusionResources(bool includeGrave)
        {
            int materialCount = Bot.Hand.Count(c => c.IsMonster()) + Bot.GetMonsterCount();
            if (includeGrave)
                materialCount += Bot.Graveyard.Count(c => c.IsMonster());
            return materialCount >= 2 && Bot.ExtraDeck.Any(c => ShaddollFusionIds.Contains(c.Id));
        }

        private bool CanFaimenaSummon(int fusionId)
        {
            List<ClientCard> materials = Bot.Hand.Concat(Bot.GetMonsters())
                .Where(c => c != null && c != Card && c.IsMonster())
                .ToList();
            return CanMakeTwoMaterialShaddoll(fusionId, materials);
        }

        private bool CanMakeTwoMaterialShaddoll(int fusionId, IList<ClientCard> materials)
        {
            if (!Bot.HasInExtra(fusionId)) return false;
            for(int i=0;i<materials.Count;i++) for(int j=i+1;j<materials.Count;j++)
                if (LegalMaterialGroup(fusionId,new List<ClientCard>{materials[i],materials[j]})) return true;
            return false;
        }

        private bool HasSchismFusionResources()
        {
            List<ClientCard> pool = Bot.Graveyard.Concat(Bot.GetMonsters().Where(c=>!c.HasType(CardType.Fusion)))
                .Where(c=>c!=null && c.IsMonster()).Distinct().ToList();
            foreach (int id in ShaddollFusionIds.Where(Bot.HasInExtra))
                for (int i=0;i<pool.Count;i++) for(int j=i+1;j<pool.Count;j++)
                {
                    if (id != CardId.ElShaddollMeshachrer && LegalMaterialGroup(id,new List<ClientCard>{pool[i],pool[j]})) return true;
                    if (id == CardId.ElShaddollMeshachrer)
                        for(int k=j+1;k<pool.Count;k++)
                            if (LegalMaterialGroup(id,new List<ClientCard>{pool[i],pool[j],pool[k]})) return true;
                }
            return false;
        }

        private bool HasSchismWindaResources()
        {
            List<ClientCard> materials = Bot.GetMonsters()
                .Concat(Bot.Graveyard)
                .Where(SafeSchismMaterial)
                .ToList();
            for (int i = 0; i < materials.Count; ++i)
            {
                for (int j = i + 1; j < materials.Count; ++j)
                {
                    ClientCard first = materials[i];
                    ClientCard second = materials[j];
                    if (((IsShaddollMonster(first) && second.HasAttribute(CardAttribute.Dark)) ||
                        (IsShaddollMonster(second) && first.HasAttribute(CardAttribute.Dark))) &&
                        SchismGroupAllowed(CardId.ElShaddollWinda,new List<ClientCard>{first,second}))
                        return true;
                }
            }
            return false;
        }

        private bool HasShaddollSendTarget()
        {
            return ShaddollMainMonsterIds.Any(id => id != CardId.ShaddollSquamata && Bot.HasInDeck(id)) ||
                ShaddollSpellTrapIds.Any(Bot.HasInDeck);
        }

        private bool HasRecoverableSpellTrap()
        {
            return Bot.Graveyard.Any(c => (c.IsSpell() || c.IsTrap()) && IsShaddollCard(c));
        }

        private bool HasRecoverableShaddollCard()
        {
            return Bot.Graveyard.Any(IsShaddollCard) || ShaddollMainMonsterIds.Any(Bot.HasInDeck) ||
                ShaddollSpellTrapIds.Any(Bot.HasInDeck);
        }

        private bool HasUsefulMeshSearch()
        {
            return (VoidCanSearchNow() && Bot.HasInDeck(CardId.VoidUnleashing)) || ShaddollSpellTrapIds.Any(Bot.HasInDeck) ||
                ShaddollMainMonsterIds.Any(Bot.HasInDeck);
        }

        private bool IsMainPhase()
        {
            return Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2;
        }

        private bool IsShaddollCard(ClientCard card)
        {
            return card != null && card.HasSetcode(ShaddollSetcode);
        }

        private bool IsShaddollMonster(ClientCard card)
        {
            return IsShaddollCard(card) && card.IsMonster();
        }

        private bool IsExtraDeckMonster(ClientCard card)
        {
            return card != null && card.IsMonster() && card.HasType(
                CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link);
        }

        private CardType GetBaseType(ClientCard card)
        {
            if (card.IsMonster()) return CardType.Monster;
            if (card.IsSpell()) return CardType.Spell;
            if (card.IsTrap()) return CardType.Trap;
            return 0;
        }

        private int GetPromptOwnerId()
        {
            ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
            if (solving != null)
                return solving.ActivatePlayer == 0 ? solving.ActivateId : 0;
            ClientCard chainCard = Duel.GetCurrentChainCard();
            return chainCard == null || chainCard.Controller != 0 ? 0 : chainCard.Id;
        }

        private bool PromptIs(int cardId)
        {
            ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
            if (solving != null)
                return solving.ActivatePlayer == 0 && solving.IsActivateCode(cardId);
            ClientCard chainCard = Duel.GetCurrentChainCard();
            return chainCard != null && chainCard.Controller == 0 && chainCard.IsCode(cardId);
        }

        private bool IsFusionPromptOwner()
        {
            return PromptIs(CardId.ShaddollFusion) ||
                PromptIs(CardId.ElShaddollFusion) ||
                PromptIs(CardId.ShaddollSchism) ||
                PromptIs(CardId.TohushaddollGrysta) ||
                PromptIs(CardId.BlazingCartesia) ||
                PromptIs(CardId.DracotailFaimena) ||
                PromptIs(CardId.TearlamentsScheiren);
        }

        private bool IsFusionRecoveryPrompt()
        {
            return PromptIs(CardId.ElShaddollConstruct) ||
                PromptIs(CardId.ElShaddollWinda) ||
                PromptIs(CardId.ElShaddollShekhinaga) ||
                PromptIs(CardId.ElShaddollAnoyatyllis);
        }
    }
}
