using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("SkyStriker2026", "AI_SkyStriker2026")]
    public class SkyStriker2026Executor : DefaultExecutor
    {
        public class CardId
        {
            public const int Raye = 26077387, Roze = 37351133, Token = 52340445;
            public const int Zero = 76072561, Kagari = 63288573, Hayate = 8491308;
            public const int Shizuku = 90673288, Amatsu = 25072579, Zeke = 75147529;
            public const int Camellia = 63013339, Azalea = 98462037;
            public const int Engage = 63166095, Linkage = 9726840, Lemnisgate = 34433770;
            public const int HornetDrones = 52340444, WidowAnchor = 98338152;
            public const int AshBlossom = 14558127, MaxxC = 23434538, DrollLockBird = 94145021;
            public const int GhostBelle = 73642296, Crossout = 65681983, Rota = 32807846;
            public const int PotOfDesires = 35261759, Upstart = 70368879, Talent = 25311006;
            public const int Vision = 20508881, Fallen = 30271097, Droplet = 24299458, Crown = 98829635;
            public const int Albion = 87746184, Ecclesia = 78397661, Typhon = 93039339;
        }

        private readonly HashSet<int> summonedLinks = new HashSet<int>();
        private bool zeroSpent, rayeTagSpent, zeroJustSummoned, enemySearched, linkageLock, shizukuSearchResolved;
        private int linkageTarget, tagTarget, recycleClicks, recyclePairs, announceId;
        private ClientCard linkageFuel;
        private bool stealAnchor;
        private int dropletCount;
        private readonly HashSet<ClientCard> crownProtected = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> setThisTurn = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> borrowedMonsters = new HashSet<ClientCard>();
        private ClientCard pendingCrown, pendingDropletTarget, pendingAnchor;
        private int pendingCrossoutLink;
        private bool rayeReviveSpent, fallenSpent, normalUsed, rozeHandSpent;
        private int plannedDropletCount;
        private bool probedSetThisTurn;
        private int probeLifePoints, observedSetDefense;
        private readonly HashSet<ClientCard> spellNegateUsed = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> baronneUsed = new HashSet<ClientCard>();

        public SkyStriker2026Executor(GameAI ai, Duel duel) : base(ai, duel)
        {
            Logger.DebugWriteLine("[SkyStriker2026] battle-first routes v12 (executor-only effect and state compatibility)");
            AddExecutor(ExecutorType.Activate, CardId.AshBlossom, DefaultAshBlossomAndJoyousSpring);
            AddExecutor(ExecutorType.Activate, CardId.MaxxC, DefaultMaxxC);
            AddExecutor(ExecutorType.Activate, CardId.GhostBelle, DefaultGhostBelleAndHauntedMansion);
            AddExecutor(ExecutorType.Activate, CardId.DrollLockBird, Droll);
            AddExecutor(ExecutorType.Activate, CardId.Crossout, Crossout);
            AddExecutor(ExecutorType.Activate, CardId.Amatsu, Amatsu);
            AddExecutor(ExecutorType.Activate, CardId.WidowAnchor, Anchor);
            AddExecutor(ExecutorType.Activate, CardId.Crown, Crown);
            AddExecutor(ExecutorType.Activate, CardId.Droplet, Droplet);
            AddExecutor(ExecutorType.Activate, CardId.Fallen, Fallen);
            AddExecutor(ExecutorType.Activate, CardId.Ecclesia, Ecclesia);
            AddExecutor(ExecutorType.Activate, CardId.Albion, Albion);
            AddExecutor(ExecutorType.Activate, CardId.Raye, Raye);
            AddExecutor(ExecutorType.Activate, CardId.Zero, Zero);
            AddExecutor(ExecutorType.Activate, CardId.Kagari, Kagari);
            AddExecutor(ExecutorType.Activate, CardId.Hayate, Hayate);
            AddExecutor(ExecutorType.Activate, CardId.Shizuku, Shizuku);
            AddExecutor(ExecutorType.Activate, CardId.Roze, Roze);
            AddExecutor(ExecutorType.Activate, CardId.Linkage, Linkage);
            AddExecutor(ExecutorType.Activate, CardId.Lemnisgate, Lemnisgate);
            AddExecutor(ExecutorType.Activate, CardId.Zeke, Zeke);
            AddExecutor(ExecutorType.Activate, CardId.Camellia, Camellia);
            AddExecutor(ExecutorType.Activate, CardId.Azalea, Azalea);
            AddExecutor(ExecutorType.Activate, CardId.Typhon, Typhon);

            AddExecutor(ExecutorType.Activate, CardId.Engage, Engage);
            AddExecutor(ExecutorType.Activate, CardId.Rota, Rota);
            AddExecutor(ExecutorType.Activate, CardId.Talent, DrawTalent);
            AddExecutor(ExecutorType.Activate, CardId.Vision, DrawVision);
            AddExecutor(ExecutorType.Activate, CardId.PotOfDesires, DrawDesires);
            AddExecutor(ExecutorType.Activate, CardId.Upstart, DrawUpstart);

            // A Linkage-only opener must set fuel before entering battle.
            AddExecutor(ExecutorType.SpellSet, SetBattleFuel);
            AddExecutor(ExecutorType.GoToBattlePhase, StartBattle);
            AddExecutor(ExecutorType.Activate, CardId.HornetDrones, Drones);
            AddExecutor(ExecutorType.Summon, CardId.Raye, NormalAce);
            AddExecutor(ExecutorType.Summon, CardId.Roze, NormalAce);
            // Situational Link-2 removal must be considered before consuming
            // Zero or converting one of the two available materials to Link-1.
            AddExecutor(ExecutorType.SpSummon, CardId.Azalea, SummonAzalea);
            AddExecutor(ExecutorType.SpSummon, CardId.Camellia, SummonCamellia);
            AddExecutor(ExecutorType.SpSummon, CardId.Zeke, SummonZeke);
            AddExecutor(ExecutorType.SpSummon, CardId.Zero, SummonZero);
            AddExecutor(ExecutorType.SpSummon, CardId.Kagari, SummonKagari);
            AddExecutor(ExecutorType.SpSummon, CardId.Hayate, SummonHayate);
            AddExecutor(ExecutorType.SpSummon, CardId.Shizuku, SummonShizuku);
            AddExecutor(ExecutorType.SpSummon, CardId.Amatsu, SummonAmatsu);
            AddExecutor(ExecutorType.SpSummon, CardId.Typhon, SummonTyphon);
            AddExecutor(ExecutorType.SpellSet, SetDefense);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        }

        private bool Own { get { return Duel.Player == 0; } }
        private bool Main1 { get { return Own && Duel.Phase == DuelPhase.Main1; } }
        private bool Main { get { return Own && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2); } }
        private bool Battle { get { return Own && Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2; } }
        private bool Open { get { return Bot.GetMonstersInMainZone().Count == 0; } }
        private bool Quiet { get { return Duel.CurrentChain.Count == 0; } }
        private bool Has(int id) { return Bot.HasInHand(id); }
        private bool Ready(int id) { return Bot.HasInExtra(id) && !summonedLinks.Contains(id); }
        private bool Access(int id) { return Bot.HasInDeck(id) || Bot.HasInGraveyard(id); }
        private bool LiveLinkage { get { return Has(CardId.Linkage) || Bot.GetSpells().Any(c => c.IsCode(CardId.Linkage) && !setThisTurn.Contains(c)); } }
        private bool CanSplit { get { return !zeroSpent && Access(CardId.Raye) && Access(CardId.Roze); } }
        private int Spells { get { return Bot.GetGraveyardSpells().Count; } }
        private ClientCard Ace { get { return Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup() && IsAce(c)); } }
        private ClientCard EnemyChain { get { return Duel.LastChainPlayer == 1 ? Duel.GetCurrentChainCard() : null; } }
        private bool IsAce(ClientCard c) { return c != null && (c.IsCode(CardId.Raye, CardId.Roze, CardId.Token) || c.HasSetcode(0x1115)); }
        private bool IsAceLink(ClientCard c) { return IsAce(c) && c.HasType(CardType.Link); }
        private bool SkySpell(ClientCard c) { return c != null && c.IsSpell() && c.HasSetcode(0x115); }
        private bool Threat(ClientCard c) { return c != null && c.Controller == 1 && c.IsFaceup() && c.IsMonster() && !c.IsDisabled() && c.HasType(CardType.Effect); }
        private int Power(ClientCard c) { return c.IsAttack() ? Math.Max(0, c.Attack) : Math.Max(0, c.Defense); }
        private int StringId(int id, int offset) { return Util.GetStringId(id, offset); }
        private bool Desc(int id, int offset) { return ActivateDescription == StringId(id, offset); }
        private bool PendingLink(int index)
        {
            return !Duel.NegatedChainIndexList.Contains(index + 1) &&
                (Duel.SolvingChainIndex == 0 || index + 1 < Duel.SolvingChainIndex);
        }

        private bool Threatened(ClientCard c)
        {
            if (c == null) return false;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                var x = Duel.CurrentChainInfo[i];
                if (PendingLink(i) && x.ActivatePlayer == 1 && x.Targets != null &&
                    x.Targets.Contains(c) && !NegationAbove(x.RelatedCard, i)) return true;
            }
            return false;
        }

        // Publicly observed recurring omni-negate; its Lua tributes itself as cost.
        private bool KnownLiveTributeNegate()
        {
            return Enemy.GetMonsters().Any(c => c.IsCode(61257789) && c.IsFaceup() && !c.IsDisabled());
        }

        private bool UnderLosingAttack(ClientCard c)
        {
            return !Own && Bot.UnderAttack && Bot.BattlingMonster == c && Enemy.BattlingMonster != null &&
                Enemy.BattlingMonster.Attack >= Power(c);
        }

        public override bool OnSelectHand() { return false; }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            summonedLinks.Clear();
            crownProtected.Clear();
            setThisTurn.Clear();
            pendingCrown = pendingDropletTarget = pendingAnchor = null;
            pendingCrossoutLink = 0;
            rayeReviveSpent = fallenSpent = normalUsed = rozeHandSpent = false;
            spellNegateUsed.Clear();
            plannedDropletCount = 0;
            probedSetThisTurn = false;
            probeLifePoints = observedSetDefense = 0;
            zeroSpent = rayeTagSpent = zeroJustSummoned = enemySearched = linkageLock = shizukuSearchResolved = false;
            linkageTarget = tagTarget = recycleClicks = recyclePairs = announceId = dropletCount = 0;
            linkageFuel = null;
            plannedClearRoze = lemnisgateLethalClear = false;
            lemnisgateGraveLink = 0;
            stealAnchor = false;
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card == null) return;
            if (previousControler == 1 && previousLocation == (int)CardLocation.MonsterZone &&
                (currentControler != 1 || currentLocation != (int)CardLocation.MonsterZone))
            {
                spellNegateUsed.Remove(card);
                baronneUsed.Remove(card);
            }
            if (previousControler == 1 && currentControler == 0 &&
                previousLocation == (int)CardLocation.MonsterZone && currentLocation == (int)CardLocation.MonsterZone)
                borrowedMonsters.Add(card);
            else if (currentControler != 0 || currentLocation != (int)CardLocation.MonsterZone)
                borrowedMonsters.Remove(card);
            if (currentControler == 0 && currentLocation == (int)CardLocation.SpellZone && card.IsFacedown()) setThisTurn.Add(card);
            else setThisTurn.Remove(card);
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone &&
                previousLocation == (int)CardLocation.Extra && IsAceLink(card))
            {
                summonedLinks.Add(card.Id);
                if (card.IsCode(CardId.Zero)) zeroJustSummoned = true;
            }
            if (previousControler == 1 && currentControler == 1 && previousLocation == (int)CardLocation.Deck &&
                currentLocation == (int)CardLocation.Hand && Duel.Phase != DuelPhase.Draw) enemySearched = true;
            if (currentLocation != (int)CardLocation.MonsterZone) crownProtected.Remove(card);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            // GameBehavior calls this BEFORE appending the new ChainInfo. The previous
            // chain link is not this activation. Use the supplied card and location.
            if (card == null) return;
            if (player == 1)
            {
                // Public chain evidence: selected negate effects responding to our Spell.
                var previous = Duel.CurrentChainInfo.LastOrDefault();
                if (previous != null && previous.ActivatePlayer == 0 && previous.RelatedCard != null &&
                    (card.IsCode(89604813, 27548199, 84815190, 37818794, 70636044) ||
                    previous.RelatedCard.IsSpell() && card.IsCode(12381100, 63767246)))
                {
                    spellNegateUsed.Add(card);
                    if (card.IsCode(84815190)) baronneUsed.Add(card);
                }
                return;
            }
            if (card.IsCode(CardId.Roze) && Duel.LastChainLocation == CardLocation.Hand) rozeHandSpent = true;
            if (card.IsCode(CardId.Zero)) { zeroSpent = true; zeroJustSummoned = false; }
            if (card.IsCode(CardId.Fallen)) fallenSpent = true;
            if (card.IsCode(CardId.Raye))
            {
                if (Duel.LastChainLocation == CardLocation.Grave) rayeReviveSpent = true;
                else if (Duel.LastChainLocation == CardLocation.MonsterZone || tagTarget != 0) rayeTagSpent = true;
            }
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo x = Duel.GetCurrentSolvingChainInfo();
            if (x != null && x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Linkage) && !Duel.IsCurrentSolvingChainNegated())
                linkageLock = true;
            if (x != null && x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Shizuku) && !Duel.IsCurrentSolvingChainNegated())
                shizukuSearchResolved = true;
            if (x != null && x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Crown) && pendingCrown != null &&
                !Duel.IsCurrentSolvingChainNegated() && pendingCrown.IsDisabled()) crownProtected.Add(pendingCrown);
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            linkageTarget = tagTarget = recycleClicks = recyclePairs = announceId = dropletCount = 0;
            linkageFuel = null;
            plannedClearRoze = lemnisgateLethalClear = false;
            lemnisgateGraveLink = 0;
            stealAnchor = false;
            pendingCrown = pendingDropletTarget = pendingAnchor = null;
            pendingCrossoutLink = 0;
            plannedDropletCount = 0;
        }

        // Route evaluation is deliberately optimistic only about an empty / one known
        // beatable monster board. It never invents a draw or unknown opponent identity.
        // Actual legal offers and LP after each attack decide subsequent actions.
        private int FirstDamage(int attack)
        {
            List<ClientCard> enemies = Enemy.GetMonsters();
            if (enemies.Count == 0) return attack;
            if (enemies.Count != 1 || !enemies[0].IsFaceup() || crownProtected.Contains(enemies[0]) ||
                !SafeBattleRemoval(enemies[0], attack)) return -1;
            return enemies[0].IsAttack() ? attack - Power(enemies[0]) : 0;
        }

        private int RayeDamage()
        {
            int first = FirstDamage(1500);
            if (first < 0 || rayeTagSpent || !Ready(CardId.Zero) || !Ready(CardId.Kagari) ||
                (!Ready(CardId.Hayate) && !Ready(CardId.Shizuku)) ||
                (!LiveLinkage && !Access(CardId.Linkage))) return 0;
            return first + 2000 + 2500 + 2500;
        }

        private int LinkageDamage()
        {
            if (!LiveLinkage || !Ready(CardId.Kagari) || !Ready(CardId.Zero) ||
                (!Ready(CardId.Hayate) && !Ready(CardId.Shizuku)) || rayeTagSpent || !CanSplit)
                return 0;
            int first = FirstDamage(1500);
            return first < 0 ? 0 : first + 2000 + 3000 + 1500;
        }

        private bool StarterInHand()
        {
            // Keep this test independent of threat ranking: that ranking itself
            // queries starter availability to estimate battle power.
            bool normal = !normalUsed && (Bot.GetMonsterCount() == 0 ||
                Open && Bot.GetMonsterCount() == 1 && IsAceLink(Ace) && !Ace.IsCode(CardId.Zero) && Ready(CardId.Zero)) &&
                (Has(CardId.Raye) || Has(CardId.Roze) || Has(CardId.Rota) && Bot.HasInDeck(CardId.Raye, CardId.Roze));
            return normal || Open && Has(CardId.Engage) && DefaultCheckWhetherBotCanSearch() ||
                Has(CardId.HornetDrones) && Open && (Ready(CardId.Kagari) || Ready(CardId.Zero)) ||
                Open && LiveLinkage &&
                (Bot.GetSpells().Any(c => !c.IsCode(CardId.Linkage)) ||
                 Bot.Hand.Any(c => c.IsSpell() && !c.IsCode(CardId.Linkage)));
        }

        private bool ImmediateRoute()
        {
            if (!Main1 || Duel.Turn <= 1) return false;
            if (Enemy.GetMonsterCount() > 0)
            {
                var clear = FinishThroughBattle();
                return clear != null && clear.Damage >= Enemy.LifePoints ||
                    Bot.GetMonsters().Any(c => c.IsCode(CardId.Hayate) && c.IsAttack() && c.Attack >= Enemy.LifePoints) &&
                    !Enemy.GetMonsters().Any(LiveDisruptor);
            }
            var plan = CurrentFinish();
            if (plan != null && plan.Damage >= Enemy.LifePoints) return true;
            if (plan != null && Bot.GetMonsterCount() > 0) return false;
            // Evaluate a known hand starter with its actual summon allowance,
            // rather than assuming a fixed 8500 route on every empty board.
            if (Bot.GetMonsterCount() == 0 && !normalUsed && Has(CardId.Raye))
            {
                var opener = FinishSnapshot();
                if (opener != null)
                {
                    opener.Bodies.Add(new FinishBody { Id = CardId.Raye, Main = true, Atk = 1500 });
                    if (FinishAfterRoze(opener, 13).Damage >= opener.LP) return true;
                }
            }
            if (Open && LinkageDamage() >= Enemy.LifePoints &&
                (Bot.GetMonstersInExtraZone().Count > 0 || Bot.GetSpells().Any(c => !c.IsCode(CardId.Linkage)) ||
                 !Has(CardId.Engage) && !Has(CardId.Rota) && Bot.Hand.Any(c => c.IsSpell() && !c.IsCode(CardId.Linkage) && CostValue(c) < 100))) return true;
            return Bot.GetMonsters().Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack)) >= Enemy.LifePoints &&
                Enemy.GetMonsterCount() == 0;
        }

        private void Trace(string route)
        {
            Logger.DebugWriteLine("[SkyStriker2026:OTK] " + route + " LP=" + Enemy.LifePoints + " phase=" + Duel.Phase);
        }

        private bool DirectLethal()
        {
            return Enemy.GetMonsterCount() == 0 &&
                Bot.GetMonsters().Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack)) >= Enemy.LifePoints;
        }

        private bool CanExpandExistingAce()
        {
            return !normalUsed && Open && Bot.GetMonsterCount() == 1 && Ace != null && IsAceLink(Ace) &&
                !Ace.IsCode(CardId.Zero) && (Ready(CardId.Zero) || CanPrepareRemovalLink()) &&
                (Has(CardId.Raye) || Has(CardId.Roze)) && (!LiveLinkage || CanPrepareRemovalLink());
        }

        private bool CanClearTyphonWithAzalea()
        {
            return !linkageLock && Ready(CardId.Azalea) && Bot.HasInMonstersZone(CardId.Typhon) &&
                (Bot.GetMonsterCount() == 1 && !normalUsed && (Has(CardId.Raye) || Has(CardId.Roze)) ||
                 Bot.GetMonsters().Any(c => c.IsCode(CardId.Raye, CardId.Roze)));
        }

        private bool StartBattle()
        {
            if (!Main1 || Duel.Turn <= 1 || !Quiet) return false;
            if (DirectLethal()) return true;
            if (Bot.GetMonsters().Any(c => c.IsCode(CardId.Hayate) && c.IsAttack() && !c.Attacked && c.Attack >= Enemy.LifePoints) &&
                !Enemy.GetMonsters().Any(LiveDisruptor)) return true;
            if (HasBorrowedMaterial() || CanConvertCamellia()) return false;
            var through = FinishThroughBattle();
            if (through != null && through.Damage >= Enemy.LifePoints)
            { Trace("battle-clear lethal: " + through.Damage); return true; }
            var finish = CurrentFinish();
            if (finish != null && finish.Damage >= Enemy.LifePoints)
            {
                Trace("replan enter battle: potential=" + finish.Damage + " first=" + finish.Action);
                return true;
            }
            if (!LiveLinkage && Has(CardId.HornetDrones) && Open && Ace != null &&
                IsAceLink(Ace) && !Ace.IsCode(CardId.Zero) && Ready(CardId.Zero)) return false;
            if (CanExpandExistingAce() || CanClearTyphonWithAzalea() ||
                Bot.GetMonsterCount() >= 2 && !Bot.HasInMonstersZone(CardId.Zero) && CanPrepareRemovalLink()) return false;
            if (!Open && Bot.GetMonsters().Count(IsAce) >= 2 && Ready(CardId.Zero) &&
                !Bot.HasInMonstersZone(CardId.Zero)) return false;
            ClientCard ace = Ace;
            if (finish == null && Enemy.GetMonsterCount() == 0 && ace != null && ace.IsCode(CardId.Raye) && RayeDamage() >= Enemy.LifePoints)
            { Trace("Raye -> Zero -> Kagari -> final Link"); return true; }
            if (finish == null && ace != null && ace.IsCode(CardId.Raye) && Enemy.GetMonsterCount() == 0 &&
                Ready(CardId.Zero) && (Access(CardId.Linkage) || LiveLinkage))
            { Trace("Raye battle conversion"); return true; }
            if (finish == null && Bot.GetMonsterCount() == 0 && LiveLinkage && Bot.GetSpells().Any(c => !c.IsCode(CardId.Linkage)) &&
                Ready(CardId.Kagari) && LinkageDamage() >= Enemy.LifePoints)
            { Trace("Linkage -> Kagari -> Zero -> Raye/Roze -> final Link"); return true; }
            if (ace != null && IsAceLink(ace) && ace.IsAttack() &&
                (ace.IsCode(CardId.Hayate) || Enemy.GetMonsterCount() == 0 ||
                 Enemy.GetMonsters().Any(c => SafeBattleRemoval(c, ace.Attack) || c.IsFacedown() && CanProbeSetMonster(ace))))
            { Trace("attack before converting existing Ace"); return true; }
            if (ace != null && ace.IsCode(CardId.Roze) && Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= ace.Attack)
                return true;
            return false;
        }

        private bool NormalAce()
        {
            if (!Main || !Quiet || normalUsed) return false;
            if (Bot.GetMonsterCount() != 0 &&
                !CanExpandExistingAce() && !CanClearTyphonWithAzalea() &&
                !(Bot.GetMonsterCount() == 1 && Bot.GetMonsters().Any(c => borrowedMonsters.Contains(c)) && Ready(CardId.Zeke))) return false;
            if (Card.IsCode(CardId.Roze) && Has(CardId.Raye)) return false;
            if (Card.IsCode(CardId.Roze) && Main1 && LinkageDamage() >= Enemy.LifePoints &&
                Bot.GetSpells().Any(c => !c.IsCode(CardId.Linkage))) return false;
            normalUsed = true;
            return true;
        }

        private bool Rota()
        {
            if (!Main || !Quiet || normalUsed || Has(CardId.Raye) || Bot.HasInMonstersZone(CardId.Raye)) return false;
            if (ImmediateRoute() || !Bot.HasInDeck(CardId.Raye, CardId.Roze)) return false;
            AI.SelectCard(CardId.Raye, CardId.Roze);
            return true;
        }

        private bool Engage()
        {
            if (!Main || !Quiet || !Open || !DefaultCheckWhetherBotCanSearch()) return false;
            if (Main1 && SpellNegateCount() > 0 && !Has(CardId.Crown) &&
                (Has(CardId.Upstart) && DefaultCheckWhetherBotCanDraw() || !normalUsed && Has(CardId.Raye) && Bot.GetMonsterCount() == 0)) return false;
            if (Main1 && Duel.Turn > 1 && Enemy.GetMonsterCount() == 0)
            {
                if (DirectLethal()) return false;
                var n = FinishSnapshot();
                if (n != null && n.Bodies.Count > 0)
                {
                    var before = FinishChoose(n, 13);
                    if (before.Damage >= n.LP) return false;
                    // Known search + the resolving Engage entering GY; no invented draw.
                    if (n.DeckLinks > 0)
                    {
                        var after = n.Copy(); after.DeckLinks--; after.Links++; after.Spells++;
                        var improved = FinishChoose(after, 13);
                        if (improved.Damage > before.Damage)
                        {
                            Trace("Engage before battle: " + before.Damage + " -> " + improved.Damage);
                            return true;
                        }
                    }
                }
                // With no body, allow the existing one-card Raye opener to retain
                // its optional Engage when its known route is already sufficient.
                if (n != null && n.Bodies.Count == 0 && ImmediateRoute() && Spells < 3 &&
                    Has(CardId.Raye)) return false;
            }
            return true;
        }

        private bool Drones()
        {
            if (!Main || !Quiet || !Open || ImmediateRoute()) return false;
            if (Bot.HasInMonstersZone(CardId.Zero)) return false;
            if (Main1 && (Has(CardId.Raye) || Has(CardId.Roze)) && Bot.GetMonsterCount() == 0) return false;
            return Bot.GetMonsterCount() == 0 || Ready(CardId.Zero) || CanPrepareRemovalLink();
        }

        private bool DrawTalent() { return Main && Quiet && !ImmediateRoute() && !DefaultCheckWhetherCardIsNegated(Card); }

        private ClientCard TalentStealTarget()
        {
            if (!Main1 || !Open || Enemy.GetMonsterCount() == 0) return null;
            var candidates = Enemy.GetMonsters().Where(c => c.IsFaceup() && CompatibleRemoval(c, RemovalMethod.Control, false, false))
                .OrderByDescending(RemovalPriority).ThenByDescending(Power).ToList();
            var target = candidates.FirstOrDefault();
            if (target == null) return null;
            int ownAttack = Bot.GetMonsters().Where(c => c.IsAttack()).Sum(c => Math.Max(0, c.Attack));
            bool lethal = Enemy.GetMonsterCount() == 1 && target.IsAttack() && ownAttack + Math.Max(0, target.Attack) >= Enemy.LifePoints;
            bool material = Ready(CardId.Zeke) &&
                (Ace != null && !Ace.IsCode(CardId.Zero) && Bot.GetMonsterCount() == 1 ||
                 Bot.GetMonsterCount() == 0 && !normalUsed && (Has(CardId.Raye) || Has(CardId.Roze)));
            return lethal || material && RemovalPriority(target) >= 65 ? target : null;
        }
        private bool DrawVision()
        {
            if (Card.Location == CardLocation.Grave) return true;
            return Main && Quiet && !ImmediateRoute() && DefaultCheckWhetherBotCanDraw() &&
                Bot.Hand.Any(c => c != Card && c.HasType(CardType.QuickPlay) && CostValue(c) < 80);
        }
        private bool DrawDesires()
        {
            if (!Main || !Quiet || ImmediateRoute() || StarterInHand() || Bot.Deck.Count < 12) return false;
            // A working field plus recovery is not a brick; do not banish ten to
            // chase marginal advantage. Reconsider when the engine is genuinely exhausted.
            if (Ace != null && (Bot.HasInGraveyard(CardId.Engage) || Has(CardId.Engage) ||
                CanSplit || Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell))) return false;
            return DefaultPotOfDesires();
        }
        private bool DrawUpstart()
        {
            if (!Main || !Quiet || ImmediateRoute() || !DefaultCheckWhetherBotCanDraw()) return false;
            if (Main1 && SpellNegateCount() > 0 && (Has(CardId.Engage) || Has(CardId.Linkage) || Has(CardId.Rota))) return true;
            if (StarterInHand() || Enemy.LifePoints <= 1500 && Ace != null) return false;
            // Before giving the opponent 1000 LP, try free Kagari recovery first.
            if (Ace != null && Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell)) return false;
            // A live Drones/Kagari recovery line must be resolved before drawing
            // at the cost of 1000 opposing LP. A token is an engine resource too.
            if (Bot.HasInMonstersZone(CardId.Token) && Ready(CardId.Kagari)) return false;
            return true;
        }

        private bool SetBattleFuel()
        {
            return Main1 && Quiet && Bot.GetMonsterCount() == 0 && LiveLinkage &&
                !Has(CardId.Raye) && !Has(CardId.Rota) && !Has(CardId.Engage) &&
                !Bot.GetSpells().Any(c => !c.IsCode(CardId.Linkage)) &&
                Card.IsSpell() && !Card.IsCode(CardId.Linkage) && CostValue(Card) < 100;
        }

        private bool SetDefense()
        {
            if (!Main || !Quiet || !Card.HasType(CardType.QuickPlay)) return false;
            // HOPT disruptions: keep the second copy for a later turn or cost.
            if (Card.IsCode(CardId.Fallen, CardId.Crown, CardId.Crossout, CardId.Lemnisgate, CardId.Droplet) &&
                Bot.GetSpells().Any(c => c != Card && c.IsCode(Card.Id))) return false;
            return Card.IsCode(CardId.Lemnisgate, CardId.WidowAnchor, CardId.Linkage, CardId.Droplet,
                CardId.Crown, CardId.Fallen, CardId.Crossout) &&
                !(Card.IsCode(CardId.Linkage) && Bot.HasInMonstersZone(CardId.Shizuku) && Ready(CardId.Zero) &&
                  summonedLinks.Contains(CardId.Shizuku) && !KnownLiveTributeNegate() && SpellNegateCount() == 0 &&
                  Bot.Hand.Count(c => c.IsCode(CardId.Linkage)) == 1);
        }

        private bool Raye()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Card.Location == CardLocation.Grave) return !rayeReviveSpent && (Bot.GetMonsterCount() == 0 || !Own);
            if (Card.Location != CardLocation.MonsterZone || rayeTagSpent) return false;
            int next = 0;
            ChainInfo hostile = Duel.CurrentChainInfo.LastOrDefault();
            if (Battle && Card.IsAttack() && !rayeReviveSpent && hostile != null &&
                hostile.ActivatePlayer == 1 && hostile.IsActivateCode(44095762))
            {
                // Mirror Force destroys all attack-position monsters, including the
                // incoming Link. Use a spare Link so Raye can revive from GY after it
                // is destroyed, rather than sacrifice Zero and its engine.
                next = Ready(CardId.Shizuku) ? CardId.Shizuku :
                    Ready(CardId.Hayate) ? CardId.Hayate : Ready(CardId.Amatsu) ? CardId.Amatsu : 0;
                if (next != 0) Logger.DebugWriteLine("[SkyStriker2026:react] Mirror Force: tag for Raye graveyard recovery");
            }
            else if (Threatened(Card))
            {
                // Dimensional Prison / targeted removal: preserve the body on EITHER turn.
                // This is an escape, not a claim that the interrupted attack dealt damage.
                next = Own && Ready(CardId.Zero) && !zeroSpent ? CardId.Zero :
                    !Own && Ready(CardId.Amatsu) ? CardId.Amatsu : BestFinalLink();
                if (next != 0) Logger.DebugWriteLine("[SkyStriker2026:react] Raye escapes hostile target");
            }
            else if (Battle && Quiet && Card.Attacked)
            {
                var plan = CurrentFinish();
                if (plan != null)
                {
                    if (plan.Damage < Enemy.LifePoints)
                    {
                        if (Bot.GetMonsterCount() != 1) return false;
                        next = Ready(CardId.Shizuku) ? CardId.Shizuku : Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell) ? CardId.Kagari : 0;
                    }
                    else { if (plan.Action != "tag") return false; next = plan.Id; }
                }
                else if (Enemy.GetMonsterCount() == 0 && LiveLinkage && CanSplit && Ready(CardId.Kagari) && Ready(CardId.Zero) &&
                    Enemy.LifePoints <= 6500 + Spells * 100)
                    next = CardId.Kagari; // Raye + Linkage: preserve Zero's split for the last two attacks.
                else if (Ready(CardId.Zero) && !zeroSpent && (LiveLinkage || Access(CardId.Linkage)))
                    next = CardId.Zero;
                else next = BestFinalLink();
            }
            else if (UnderLosingAttack(Card))
            {
                if (AlreadyCovered(Enemy.BattlingMonster)) return false;
                next = DefensiveTag();
            }
            else if (!Own && Quiet && Duel.Phase == DuelPhase.End)
                next = Ready(CardId.Shizuku) ? CardId.Shizuku : BestFinalLink();
            if (next == 0) return false;
            tagTarget = next;
            Trace("Raye tag to " + next);
            return true;
        }

        // Bounded direct-damage lookahead. Rebuild from the real duel state on
        // every offer; never assume an opponent response or a future draw.
        private sealed class FinishBody
        {
            public int Id, Atk;
            public bool Main, Attacked, Kagari, Disabled;
            public FinishBody Copy() { return (FinishBody)MemberwiseClone(); }
        }
        private sealed class FinishState
        {
            public List<FinishBody> Bodies = new List<FinishBody>();
            public int LP, Spells, Links, GraveLinks, DeckLinks, Fuel, Mask;
            public bool Tag, Split, RayeGY, RozeGY, ZeroGY, RayeAccess, RozeAccess, RozeHand;
            public FinishState Copy()
            {
                var n = (FinishState)MemberwiseClone();
                n.Bodies = Bodies.Select(b => b.Copy()).ToList();
                return n;
            }
        }
        private sealed class FinishPlan
        {
            public int Damage, Steps, Id;
            public string Action = "";
            public bool ClearRoze;
        }
        private static readonly int[] FinishIds = { CardId.Zero, CardId.Kagari, CardId.Hayate, CardId.Shizuku };
        private int FinishBit(int id) { return 1 << Array.IndexOf(FinishIds, id); }
        private FinishState FinishSnapshot() { return BuildFinishSnapshot(false); }
        private FinishState BuildFinishSnapshot(bool afterBoardClear)
        {
            if (!Own || !afterBoardClear && Enemy.GetMonsterCount() != 0 ||
                Bot.GetMonsters().Any(c => !c.IsFaceup() || !IsAce(c))) return null;
            var n = new FinishState
            {
                LP = Enemy.LifePoints, Spells = Spells,
                Links = Bot.Hand.Count(c => c.IsCode(CardId.Linkage)) +
                    Bot.GetSpells().Count(c => c.IsCode(CardId.Linkage) && !setThisTurn.Contains(c)),
                GraveLinks = Bot.Graveyard.Count(c => c.IsCode(CardId.Linkage)),
                DeckLinks = Bot.GetCardCountInDeck(CardId.Linkage),
                Fuel = Bot.GetSpells().Count(c => !c.IsCode(CardId.Linkage)),
                Tag = !rayeTagSpent, Split = !zeroSpent,
                RayeGY = Bot.HasInGraveyard(CardId.Raye), RozeGY = Bot.HasInGraveyard(CardId.Roze),
                ZeroGY = Bot.HasInGraveyard(CardId.Zero),
                RayeAccess = Access(CardId.Raye), RozeAccess = Access(CardId.Roze),
                RozeHand = !rozeHandSpent && Has(CardId.Roze)
            };
            foreach (int id in FinishIds)
                // A Link summoned on a PREVIOUS turn does not consume this turn's
                // summon allowance. Its next copy becomes legal when the old body leaves.
                if (Ready(id)) n.Mask |= FinishBit(id);
            foreach (var c in Bot.GetMonsters())
                n.Bodies.Add(new FinishBody { Id = c.Id, Main = c.Sequence < 5, Attacked = c.Attacked || !c.IsAttack(),
                    Disabled = c.IsDisabled(), Kagari = c.IsCode(CardId.Kagari) && !c.IsDisabled(),
                    Atk = Math.Max(0, c.Attack) - (c.IsCode(CardId.Kagari) && !c.IsDisabled() ? Spells * 100 : 0) });
            return n;
        }
        private static int FinishAttack(FinishState n, FinishBody b)
        { return Math.Max(0, b.Atk + (b.Kagari ? n.Spells * 100 : 0)); }
        private static void FinishSend(FinishState n, int index)
        {
            int id = n.Bodies[index].Id;
            if (id == CardId.Raye) { n.RayeGY = true; n.RayeAccess = true; }
            if (id == CardId.Roze) { n.RozeGY = true; n.RozeAccess = true; }
            if (id == CardId.Zero) n.ZeroGY = true;
            n.Bodies.RemoveAt(index);
        }
        private void FinishSummon(FinishState n, int id, bool linkage)
        {
            n.Mask &= ~FinishBit(id);
            bool dark = n.RayeGY || n.Bodies.Any(b => b.Id == CardId.Raye);
            bool light = n.RozeGY || n.ZeroGY || id == CardId.Zero ||
                n.Bodies.Any(b => b.Id == CardId.Roze || b.Id == CardId.Zero);
            n.Bodies.Add(new FinishBody { Id = id, Main = false, Kagari = id == CardId.Kagari,
                Atk = (id == CardId.Zero ? 2000 : 1500) + (linkage && dark && light ? 1000 : 0) });
        }
        private static bool BetterFinish(FinishPlan a, FinishPlan b, int lp)
        {
            bool al = a.Damage >= lp, bl = b.Damage >= lp;
            if (al != bl) return al;
            if (al && a.Steps != b.Steps) return a.Steps < b.Steps;
            if (a.Damage != b.Damage) return a.Damage > b.Damage;
            return a.Steps < b.Steps;
        }
        private static FinishPlan FinishWrap(FinishPlan next, string action, int id, int damage, bool clear)
        {
            return new FinishPlan { Damage = damage + next.Damage, Steps = next.Steps + 1,
                Id = id, Action = action, ClearRoze = clear };
        }
        // Each root query owns its cache; no predictions survive a real action,
        // interruption, or another duel. Limit retained entries, not legal offers.
        private Dictionary<string, FinishPlan> finishCache;

        private string FinishKey(FinishState n, int depth)
        {
            return depth + ":" + n.LP + ":" + n.Spells + ":" + n.Links + ":" + n.GraveLinks +
                ":" + n.DeckLinks + ":" + n.Fuel + ":" + n.Mask + ":" +
                (n.Tag ? 1 : 0) + (n.Split ? 1 : 0) + (n.RayeGY ? 1 : 0) +
                (n.RozeGY ? 1 : 0) + (n.ZeroGY ? 1 : 0) + (n.RayeAccess ? 1 : 0) +
                (n.RozeAccess ? 1 : 0) + (n.RozeHand ? 1 : 0) + ":" +
                string.Join(";", n.Bodies.Select(b => b.Id + "," + b.Atk + "," +
                    (b.Main ? 1 : 0) + (b.Attacked ? 1 : 0) + (b.Kagari ? 1 : 0) + (b.Disabled ? 1 : 0)));
        }

        private FinishPlan FinishChoose(FinishState n, int depth)
        {
            bool root = finishCache == null;
            if (root) finishCache = new Dictionary<string, FinishPlan>();
            try
            {
                string key = FinishKey(n, depth);
                FinishPlan result;
                if (finishCache.TryGetValue(key, out result)) return result;
                result = FinishChooseCore(n, depth);
                if (finishCache.Count < 12000) finishCache[key] = result;
                return result;
            }
            finally
            {
                if (root) finishCache = null;
            }
        }

        private FinishPlan FinishChooseCore(FinishState n, int depth)
        {
            var best = new FinishPlan();
            if (depth <= 0 || n.LP <= 0) return best;
            for (int i = 0; i < n.Bodies.Count; i++)
            {
                var b = n.Bodies[i];
                if (!b.Attacked && FinishAttack(n, b) > 0)
                {
                    var q = n.Copy(); int d = FinishAttack(n, b);
                    q.Bodies[i].Attacked = true; q.LP -= d;
                    var a = FinishWrap(FinishChoose(q, depth - 1), "attack", b.Id, d, false);
                    if (BetterFinish(a, best, n.LP)) best = a;
                }
                if (b.Id == CardId.Raye && !b.Disabled && n.Tag && b.Attacked && !n.Bodies.Any(c => !c.Main))
                {
                    foreach (int id in FinishIds.Where(id => (n.Mask & FinishBit(id)) != 0))
                    {
                        var q = n.Copy(); q.Tag = false; FinishSend(q, i); FinishSummon(q, id, false);
                        var a = FinishWrap(FinishAfterSummon(q, id, depth - 1), "tag", id, 0, false);
                        if (BetterFinish(a, best, n.LP)) best = a;
                    }
                }
                if (b.Id == CardId.Zero && !b.Disabled && b.Attacked && n.Split && n.RayeAccess && n.RozeAccess &&
                    n.Bodies.Count(c => c.Main) <= 3)
                {
                    for (int clear = 0; clear <= 1; clear++)
                    {
                        var q = n.Copy(); q.Split = false; FinishSend(q, i);
                        q.RayeGY = false; q.RozeGY = clear == 1;
                        q.Bodies.Add(new FinishBody { Id = CardId.Raye, Main = true, Atk = 1500 });
                        if (clear == 0) q.Bodies.Add(new FinishBody { Id = CardId.Roze, Main = true, Atk = 1500 });
                        var a = FinishWrap(FinishAfterRoze(q, depth - 1), "split", CardId.Zero, 0, clear == 1);
                        if (BetterFinish(a, best, n.LP)) best = a;
                    }
                }
            }
            if (n.Links > 0 && !n.Bodies.Any(b => b.Main) &&
                (n.Bodies.Count == 0 ? n.Fuel > 0 : n.Bodies.Count == 1 && n.Bodies[0].Attacked))
            {
                foreach (int id in FinishIds.Where(id => (n.Mask & FinishBit(id)) != 0))
                {
                    // Linkage can replace an old copy with a fresh copy of the same
                    // name, provided the turn's summon allowance is unused.
                    var q = n.Copy(); q.Links--; q.GraveLinks++; q.Spells++;
                    if (q.Bodies.Count > 0) FinishSend(q, 0);
                    else { q.Fuel--; /* facedown fuel might be a trap; no speculative spell bonus */ }
                    FinishSummon(q, id, true);
                    var a = FinishWrap(FinishAfterSummon(q, id, depth - 1), "linkage", id, 0, false);
                    if (BetterFinish(a, best, n.LP)) best = a;
                }
            }
            return best;
        }
        private FinishPlan FinishAfterRoze(FinishState n, int depth)
        {
            var best = FinishChoose(n, depth);
            if (depth <= 0 || !n.RozeHand || n.Bodies.Count(b => b.Main) >= 5) return best;
            var z = n.Copy(); z.RozeHand = false;
            z.Bodies.Add(new FinishBody { Id = CardId.Roze, Main = true, Atk = 1500 });
            var extend = FinishWrap(FinishChoose(z, depth - 1), "roze", CardId.Roze, 0, false);
            return BetterFinish(extend, best, n.LP) ? extend : best;
        }

        private FinishPlan FinishAfterSummon(FinishState n, int id, int depth)
        {
            var best = FinishAfterRoze(n, depth);
            if (depth <= 0) return best;
            var q = n.Copy();
            if (id == CardId.Kagari && q.GraveLinks > 0)
            {
                q.GraveLinks--; q.Spells--; q.Links++;
            }
            else if (id == CardId.Zero && q.Split && (q.GraveLinks > 0 || q.DeckLinks > 0))
            {
                q.Split = false; q.Links++;
                if (q.DeckLinks > 0) q.DeckLinks--;
                else { q.GraveLinks--; q.Spells--; }
            }
            else return best;
            var a = FinishWrap(FinishAfterRoze(q, depth - 1), "recover", id, 0, false);
            return BetterFinish(a, best, n.LP) ? a : best;
        }
        // One visible, battle-removable monster: simulate the attack that
        // clears it, then replan the remaining direct damage. No hidden DEF.
        private FinishPlan FinishThroughBattle()
        {
            if (!Own || Enemy.GetMonsterCount() != 1) return null;
            var blocker = Enemy.GetMonsters().First();
            if (!blocker.IsFaceup() || LiveDisruptor(blocker)) return null;
            var n = BuildFinishSnapshot(true);
            if (n == null) return null;
            FinishPlan best = null;
            for (int i = 0; i < n.Bodies.Count; i++)
            {
                var b = n.Bodies[i];
                int attack = FinishAttack(n, b);
                if (b.Attacked || !SafeBattleRemoval(blocker, attack)) continue;
                var q = n.Copy(); q.Bodies[i].Attacked = true;
                int damage = blocker.IsAttack() ? attack - Power(blocker) : 0;
                q.LP -= damage;
                var route = FinishWrap(FinishChoose(q, 12), "clear-attack", b.Id, damage, false);
                if (best == null || BetterFinish(route, best, n.LP)) best = route;
            }
            return best;
        }

        private FinishPlan CurrentFinish()
        {
            var n = FinishSnapshot();
            return n == null ? null : FinishChoose(n, 13);
        }
        private bool PreferFinishRecovery(int id)
        {
            var n = FinishSnapshot();
            if (n == null) return true;
            return FinishAfterSummon(n, id, 13).Action == "recover";
        }
        private bool RecoveryForLethal(int id)
        {
            var n = FinishSnapshot();
            if (n == null) return false;
            var p = FinishAfterSummon(n, id, 13);
            return p.Action == "recover" && p.Damage >= n.LP;
        }
        private bool plannedClearRoze, lemnisgateLethalClear;
        private int lemnisgateGraveLink;

        private bool Zero()
        {
            if (zeroSpent || DefaultCheckWhetherCardIsNegated(Card)) return false;
            bool search = Desc(CardId.Zero, 0) || ActivateDescription == -1 && zeroJustSummoned;
            if (search)
            {
                if ((Battle || Main1 && Duel.Turn > 1) && Enemy.GetMonsterCount() == 0 &&
                    (Access(CardId.Linkage) || CanSplit))
                {
                    var n = FinishSnapshot();
                    if (n != null && FinishAfterSummon(n, CardId.Zero, 13).Damage < n.LP)
                        return true; // nonlethal: preserve follow-up instead of forcing split
                    return PreferFinishRecovery(CardId.Zero);
                }
                if (Main1 && Enemy.GetMonsterCount() > 1 && Enemy.GetMonsters().Any(c => c.IsFacedown() || BattleProtected(c))) return true;
                if (!Own && CanSplit && (Bot.UnderAttack || SurvivalRisk() || Enemy.GetMonsters().Any(LiveDisruptor)))
                { Trace("reserve Zero split for defense"); return false; }
                // Kagari/other Linkage opener must reserve the shared HOPT for split.
                if (Own && Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2 && CanSplit &&
                    (!rayeTagSpent || summonedLinks.Contains(CardId.Kagari) && Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= Card.Attack + 3000) &&
                    (summonedLinks.Contains(CardId.Kagari) || LiveLinkage || Battle))
                { Trace("decline Zero search; reserve split"); return false; }
                return true;
            }
            if (!Desc(CardId.Zero, 1) || !CanSplit) return false;
            if (Battle && Quiet && Card.Attacked)
            {
                var plan = CurrentFinish();
                if (plan == null && Enemy.GetMonsterCount() > 0)
                {
                    // Split on a blocked board only if the destruction clears a
                    // genuine obstacle or the resulting Hayate line finishes.
                    bool clear = Enemy.GetMonsters().Any(c => c.IsFaceup() &&
                        RemovalPriority(c) >= 65 && ZeroDestroyTarget(c));
                    bool hayateLethal = !rayeTagSpent && Ready(CardId.Hayate) && Enemy.LifePoints <= 1500;
                    if (!clear && !hayateLethal || probedSetThisTurn && Bot.LifePoints < probeLifePoints &&
                        Enemy.GetMonsters().Count(c => c.IsFacedown()) > 1 && !hayateLethal) return false;
                }
                if (plan != null)
                {
                    if (plan.Damage < Enemy.LifePoints || plan.Action != "split") return false;
                    plannedClearRoze = plan.ClearRoze;
                    Trace("replan split; self-clear Roze=" + plannedClearRoze + " potential=" + plan.Damage);
                }
                else if (rayeTagSpent && LiveLinkage && Ready(CardId.Kagari)) return false;
                Trace("Zero split after attack");
                return true;
            }
            // Do not tribute Zero just because an unrelated opposing effect was activated.
            // Keep a live board and force the opponent to commit removal first.
            if (Threatened(Card)) return true;
            if (!Own && UnderLosingAttack(Card)) return !AlreadyCovered(Enemy.BattlingMonster);
            if (!Own && Quiet && SurvivalRisk() && !Enemy.GetMonsters().Any(SpellNegator) &&
                Enemy.GetMonsters().Count(c => c.IsFaceup() && RemovalPriority(c) >= 65) >= 2 &&
                Enemy.GetMonsters().Any(c => ZeroDestroyTarget(c) && RemovalPriority(c) >= 65)) return true;
            if (!Own && Quiet && Duel.Phase == DuelPhase.End && !KnownLiveTributeNegate() &&
                Enemy.GetMonsters().Any(c => c.IsFaceup() && Power(c) >= Card.Attack && ZeroDestroyTarget(c)))
                return true;
            return false;
        }

        private int KagariBaseDamage() { return 1500 + Spells * 100; }

        private int DefensiveTag()
        {
            int enemy = Enemy.BattlingMonster == null ? 0 : Enemy.BattlingMonster.Attack;
            if (Ready(CardId.Zero) && !zeroSpent && CanSplit) return CardId.Zero;
            if (Ready(CardId.Kagari) && KagariBaseDamage() > enemy) return CardId.Kagari;
            if (Ready(CardId.Shizuku) && 1500 + Spells * 100 > enemy) return CardId.Shizuku;
            if (Ready(CardId.Amatsu)) return CardId.Amatsu;
            // A weak replacement with no revival left just consumes the Extra Deck.
            if (rayeReviveSpent) return 0;
            return Ready(CardId.Shizuku) ? CardId.Shizuku : BestFinalLink();
        }

        private int BestFinalLink()
        {
            // On an open board Hayate's direct-attack effect has no advantage.
            // Compare real available damage rather than a fixed Extra Deck order.
            // Kagari can decline recovery if the last 100 ATK is needed for lethal.
            if (Battle && Enemy.GetMonsterCount() == 0 && Ready(CardId.Kagari) &&
                KagariBaseDamage() > 1500) return CardId.Kagari;
            if (Ready(CardId.Hayate)) return CardId.Hayate;
            if (Ready(CardId.Kagari)) return CardId.Kagari;
            if (Ready(CardId.Shizuku)) return CardId.Shizuku;
            if (Ready(CardId.Amatsu)) return CardId.Amatsu;
            return 0;
        }

        private bool Linkage()
        {
            if (!Open || Duel.CurrentChainInfo.Any(x => x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Linkage)))
                return false;
            ClientCard ace = Ace;
            ClientCard fuel = ace != null && ace.Sequence >= 5 ? ace :
                Bot.GetSpells().Where(c => c != Card && !c.IsCode(CardId.Linkage)).OrderBy(CostValue).FirstOrDefault();
            if (fuel == null) return false;
            int next = 0;
            if (Battle && Quiet)
            {
                var plan = CurrentFinish();
                if (plan != null)
                {
                    if (plan.Damage < Enemy.LifePoints || plan.Action != "linkage") return false;
                    next = plan.Id;
                }
                else if (ace == null && Ready(CardId.Kagari)) next = CardId.Kagari;
                else if (ace != null && ace.Attacked)
                {
                    if (Enemy.GetMonsterCount() > 0)
                    {
                        if (!Ready(CardId.Hayate) || Enemy.LifePoints > 2500) return false;
                        bool boosted = Bot.HasInGraveyard(CardId.Raye) && (Bot.HasInGraveyard(CardId.Roze) ||
                            Bot.HasInGraveyard(CardId.Zero) || ace.IsCode(CardId.Zero));
                        if (Enemy.LifePoints > (boosted ? 2500 : 1500)) return false;
                        next = CardId.Hayate;
                    }
                    else if (ace.IsCode(CardId.Zero) && CanSplit && !rayeTagSpent) return false;
                    else if (ace.IsCode(CardId.Zero) && Ready(CardId.Kagari)) next = CardId.Kagari;
                    else if (ace.IsCode(CardId.Kagari, CardId.Hayate, CardId.Shizuku) &&
                        Ready(CardId.Zero) && CanSplit && (!rayeTagSpent || Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= 5000)) next = CardId.Zero;
                    else next = BestFinalLink();
                }
            }
            else if (ace != null && Threatened(ace))
            {
                // After an interrupted Zero attack, Kagari can recover the resolving
                // Linkage and extend instead of spending our last conversion on Hayate.
                next = Own && Battle && Ready(CardId.Kagari) ? CardId.Kagari :
                    Ready(CardId.Zero) ? CardId.Zero : BestFinalLink();
            }
            else if (!Own && Bot.UnderAttack && DangerousAttacker(Enemy.BattlingMonster) &&
                (ace == null || UnderLosingAttack(ace)) && !AlreadyCovered(Enemy.BattlingMonster))
            {
                if (Ready(CardId.Zero) && CanSplit && (ace == null || !ace.IsCode(CardId.Zero)))
                    next = CardId.Zero;
                else if (Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell)) next = CardId.Kagari;
                else if (Ready(CardId.Shizuku)) next = CardId.Shizuku;
            }
            else if (Own && Quiet && Duel.Phase == DuelPhase.End && ace != null &&
                ace.IsCode(CardId.Shizuku) && shizukuSearchResolved && Ready(CardId.Zero) && !KnownLiveTributeNegate() &&
                SpellNegateCount() == 0)
                next = CardId.Zero;
            else if (Main && Quiet && (Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2 || Main1 && ace == null))
            {
                var opening = Main1 ? CurrentFinish() : null;
                if (opening != null && opening.Damage >= Enemy.LifePoints) return false;
                if (ace == null && Ready(CardId.Kagari) && (Bot.Graveyard.Any(SkySpell) || !Has(CardId.Raye) && !Has(CardId.Engage) && !Has(CardId.Rota) && !Has(CardId.HornetDrones))) next = CardId.Kagari;
                else if (ace != null && !ace.IsCode(CardId.Zero, CardId.Shizuku) &&
                    Ready(CardId.Zero) && !Ready(CardId.Shizuku)) next = CardId.Zero;
            }
            if (next == 0 || ace != null && ace.IsCode(next) && !Ready(next)) return false;
            linkageFuel = fuel;
            linkageTarget = next;
            Trace("Linkage -> " + next + " using " + fuel.Id);
            return true;
        }

        private bool Kagari()
        {
            if (Card.Location != CardLocation.MonsterZone || DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Battle && Enemy.GetMonsterCount() == 0 && !Card.Attacked)
            {
                int damage = Card.Attack + Bot.GetMonsters().Where(c => c != Card && c.IsAttack() && !c.Attacked)
                    .Sum(c => Math.Max(0, c.Attack));
                // Recovering a Spell removes 100 ATK. Keep exact lethal instead.
                if (damage >= Enemy.LifePoints && damage - 100 < Enemy.LifePoints)
                {
                    Trace("Kagari decline recovery; preserve lethal ATK=" + damage);
                    return false;
                }
                var finish = CurrentFinish();
                if (finish != null && finish.Damage >= Enemy.LifePoints &&
                    Bot.HasInGraveyard(CardId.Linkage) && !PreferFinishRecovery(CardId.Kagari)) return false;
            }
            return true;
        }
        private bool Hayate() { return !DefaultCheckWhetherCardIsNegated(Card); }
        private bool Shizuku() { return !DefaultCheckWhetherCardIsNegated(Card); }
        private bool Roze()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Card.Location == CardLocation.Grave)
            {
                bool useful = Enemy.GetMonsters().Any(c => Threat(c) && RemovalPriority(c) >= 65 &&
                    CompatibleRemoval(c, RemovalMethod.Negate, true, true));
                if (!Own) return useful || Bot.GetMonsterCount() == 0;
                if (Battle) return Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= 1500 ||
                    useful && !LiveLinkage;
                return useful && !LiveLinkage && !Has(CardId.Engage) &&
                    !Bot.GetSpells().Any(c => c.IsCode(CardId.WidowAnchor));
            }
            // A hand Roze is not needed for the Raye OTK and blocks all Striker spells.
            if (Card.Location != CardLocation.Hand) return false;
            if (Battle && Enemy.GetMonsterCount() == 0 &&
                (Quiet || Duel.CurrentChainInfo.All(x => x.ActivatePlayer == 0)))
            {
                var n = FinishSnapshot();
                if (n == null || rozeHandSpent || n.Bodies.Count(b => b.Main) >= 5) return false;
                var before = FinishChoose(n, 13);
                n.RozeHand = false;
                n.Bodies.Add(new FinishBody { Id = CardId.Roze, Main = true, Atk = 1500 });
                return before.Damage < n.LP && FinishChoose(n, 13).Damage >= n.LP;
            }
            return Main && Duel.Turn == 1 && Ready(CardId.Zero) &&
                Bot.GetMonsters().Count == 1 && IsAce(Bot.GetMonsters()[0]) && !Bot.HasInMonstersZone(CardId.Zero) &&
                !Has(CardId.Engage) && !Bot.HasInGraveyard(CardId.Engage);
        }

        private bool SummonZero() { return Main && Quiet && Ready(CardId.Zero) &&
            !Bot.HasInMonstersZone(CardId.Zero) && Bot.GetMonsters().Count(IsAce) >= 2 &&
            !(Main1 && Duel.Turn > 1 && DirectLethal()); }
        private bool SummonKagari()
        {
            if (!Main || !Quiet || !Ready(CardId.Kagari) || Bot.HasInMonstersZone(CardId.Zero) || CanClearTyphonWithAzalea()) return false;
            if ((Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2) && Bot.HasInMonstersZone(CardId.Shizuku)) return false;
            if (Main1 && Duel.Turn > 1 && Bot.HasInMonstersZone(CardId.Raye) && RayeDamage() >= Enemy.LifePoints) return false;
            if (Main1 && Duel.Turn > 1 && Bot.HasInMonstersZone(CardId.Roze) && LiveLinkage && Ready(CardId.Hayate))
                return false;
            return CanConvertCamellia() || Bot.Graveyard.Any(SkySpell) || Bot.HasInMonstersZone(CardId.Token) ||
                Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2;
        }
        private bool SummonHayate()
        {
            return Main1 && Duel.Turn > 1 && Quiet && Ready(CardId.Hayate) && !CanClearTyphonWithAzalea() &&
                !Bot.HasInMonstersZone(CardId.Zero) && !(Enemy.GetMonsterCount() == 0 && Bot.HasInMonstersZone(CardId.Raye) && RayeDamage() >= Enemy.LifePoints);
        }
        private bool PreferAmatsu()
        {
            // Rewrite a >=2000 ATK monster field effect into destruction of
            // an Ace Link. Raye recovery can preserve a body afterward.
            return Ready(CardId.Amatsu) && Bot.GetMonsters().Any(c => IsAceLink(c) && !c.IsCode(CardId.Zero)) &&
                Bot.HasInGraveyard(CardId.Raye) && Enemy.GetMonsters().Any(c =>
                    Threat(c) && c.Attack >= 2000 && (EngineHub(c) || SpellNegator(c))) &&
                (SurvivalRisk() || Enemy.GetMonsters().Count(LiveDisruptor) >= 2);
        }

        private bool SummonShizuku()
        {
            return Main && Quiet && Ready(CardId.Shizuku) && !PreferAmatsu() && !CanClearTyphonWithAzalea() && !Bot.HasInMonstersZone(CardId.Zero) &&
                (Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2 || CanConvertCamellia());
        }
        private bool SummonAmatsu() { return Main && Quiet && Ready(CardId.Amatsu) && !CanClearTyphonWithAzalea() && !Bot.HasInMonstersZone(CardId.Zero) &&
            (PreferAmatsu() || !Ready(CardId.Shizuku) && !Bot.HasInMonstersZone(CardId.Shizuku)) &&
            (Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2 || CanConvertCamellia()); }
        private bool LinkRemovalTarget(ClientCard c)
        {
            return CompatibleRemoval(c, RemovalMethod.Banish, true, true) && !AlreadyCovered(c) &&
                RemovalPriority(c) >= 65;
        }

        private bool HasBorrowedMaterial()
        {
            return Bot.GetMonsterCount() == 2 && Ready(CardId.Zeke) &&
                Bot.GetMonsters().Any(c => borrowedMonsters.Contains(c)) &&
                Bot.GetMonsters().Any(c => IsAce(c) && !c.IsCode(CardId.Zero));
        }

        private bool CanConvertCamellia()
        {
            return Bot.HasInMonstersZone(CardId.Camellia) && Enemy.GetMonstersInMainZone().Count < 5 &&
                Enemy.GetMonsters().Any(c => LinkRemovalTarget(c) && CompatibleRemoval(c, RemovalMethod.Send, true, true)) &&
                (Ready(CardId.Kagari) || Ready(CardId.Hayate) || Ready(CardId.Shizuku) || Ready(CardId.Amatsu));
        }

        private bool CanPrepareRemovalLink()
        {
            return Enemy.GetMonsters().Any(c => c.IsFaceup() && LinkRemovalTarget(c)) &&
                (Ready(CardId.Zeke) || Ready(CardId.Camellia) || !linkageLock && Ready(CardId.Azalea));
        }

        private bool SummonZeke()
        {
            return Main && Quiet && Ready(CardId.Zeke) && !DirectLethal() &&
                Bot.GetMonsterCount() >= 2 && !Bot.HasInMonstersZone(CardId.Zero) &&
                (HasBorrowedMaterial() || Enemy.GetMonsters().Any(c => c.IsFaceup() && LinkRemovalTarget(c)));
        }

        private bool SummonCamellia()
        {
            if (!Main || !Quiet || !Ready(CardId.Camellia) || DirectLethal() ||
                Bot.HasInMonstersZone(CardId.Zero) ||
                Bot.GetMonsters().Count(c => c.IsFaceup() && c.HasType(CardType.Effect)) < 2) return false;
            // Camellia can send a problem monster to GY when converted into
            // another Ace. Only commit if a follow-up Link-1 is available.
            bool convert = Ready(CardId.Kagari) || Ready(CardId.Hayate) || Ready(CardId.Shizuku) || Ready(CardId.Amatsu);
            return convert && Enemy.GetMonstersInMainZone().Count < 5 && Enemy.GetMonsters().Any(c =>
                LinkRemovalTarget(c) && CompatibleRemoval(c, RemovalMethod.Send, true, true));
        }

        private bool SummonAzalea()
        {
            if (!Main || !Quiet || linkageLock || !Ready(CardId.Azalea) || DirectLethal() ||
                Bot.GetMonsterCount() < 2 || Bot.HasInMonstersZone(CardId.Zero)) return false;
            if (Bot.HasInMonstersZone(CardId.Typhon)) return true; // restore access to empty-main-zone spells, even on a clear field
            // Azalea destroys itself after successful removal with <=3 spells.
            // Prefer a lasting body when possible; use Zeke/Camellia in that case.
            return Spells >= 4 && Enemy.GetMonsters().Any(c => c.IsFaceup() && LinkRemovalTarget(c) &&
                CompatibleRemoval(c, RemovalMethod.Destroy, true, true) && !c.IsCode(44508094, 61257789));
        }
        private bool SummonTyphon()
        {
            if (!Main || !Quiet || linkageLock || ImmediateRoute() || DirectLethal() ||
                Enemy.GetMonsterCount() == 0 || Bot.GetMonsterCount() == 0) return false;
            // Last resort, not a generic upgrade. Its alternate Xyz summon locks
            // summoning for the turn and occupies the Main Monster Zone afterward.
            // One blocker + lethal after bounce is the narrow exception.
            if (Main1 && Enemy.GetMonsterCount() == 1 && Enemy.LifePoints <= 2900 &&
                Enemy.GetMonsters().Any(c => CompatibleRemoval(c, RemovalMethod.Bounce, true, false))) return true;
            bool emergency = SurvivalRisk() && Enemy.GetMonsters().Any(c => c.IsFaceup() &&
                (c.Attack >= 3000 && LiveDisruptor(c) || BattleProtected(c))) &&
                !Bot.GetSpells().Any(c => c.IsCode(CardId.Crown, CardId.WidowAnchor, CardId.Droplet, CardId.Fallen));
            if (emergency && (Duel.Phase == DuelPhase.Main2 || !Open && normalUsed))
            {
                Logger.DebugWriteLine("[SkyStriker2026:defend] TY-PHON emergency over stalled engine");
                return true;
            }
            if (StarterInHand() || LiveLinkage || CanExpandExistingAce() ||
                Bot.HasInMonstersZone(CardId.Zero) && CanSplit ||
                Ace != null && Ready(CardId.Kagari) && Bot.Graveyard.Any(SkySpell))
            {
                Logger.DebugWriteLine("[SkyStriker2026:hold] TY-PHON would lock a live Striker engine");
                return false;
            }
            // A face-down monster by itself is not evidence of an emergency.
            return Enemy.GetMonsters().Any(c => c.IsFaceup() && !crownProtected.Contains(c) &&
                (c.Attack >= 3000 || Power(c) >= 2900)) &&
                (Ace == null || Enemy.GetMonsters().All(c => !c.IsFaceup() || Power(c) >= Ace.Attack));
        }

        // The engine offers Droll only after a legal add from Main Deck, including draws.
        private bool Droll() { return !Own && Duel.Phase != DuelPhase.Draw && !DefaultCheckWhetherCardIsNegated(Card); }
        private bool Crossout()
        {
            ClientCard c = EnemyChain;
            if (c == null || c.Id == 0 || !Bot.HasInDeck(c.Id) || AlreadyCovered(c)) return false;
            pendingCrossoutLink = Duel.CurrentChainInfo.Count;
            announceId = c.Id;
            return true;
        }
        public override int OnAnnounceCard(IList<int> avail)
        { return announceId != 0 && avail.Contains(announceId) ? announceId : base.OnAnnounceCard(avail); }

        private ClientCard BestEnemy(IEnumerable<ClientCard> cards)
        {
            return cards.Where(c => c.Controller == 1 && !crownProtected.Contains(c))
                .OrderByDescending(RemovalPriority).ThenByDescending(c => c.IsMonster() && c.IsFaceup() && !c.IsDisabled())
                .ThenByDescending(c => c.IsMonster() ? Power(c) : 1800).FirstOrDefault();
        }
        private bool Crown()
        {
            ClientCard c = EnemyChain;
            // Crown also prevents attack and destruction; never use it as a generic board breaker.
            if (Threat(c) && c.Location == CardLocation.MonsterZone && CompatibleRemoval(c, RemovalMethod.Negate, false, false) && !PendingNegation(c) &&
                (!Own || !ImmediateRoute() || Bot.GetMonsters().Any(Threatened)))
            {
                pendingCrown = c;
                return true;
            }
            // Crown is non-targeting and blocks attacks, not merely effects.
            // Spend it when a declared attack threatens the body or survival.
            var attacker = Enemy.BattlingMonster;
            if (DangerousAttacker(attacker) && CompatibleRemoval(attacker, RemovalMethod.Negate, false, false))
            {
                pendingCrown = attacker;
                Logger.DebugWriteLine("[SkyStriker2026:defend] Crown stops dangerous attack");
                return true;
            }
            // Against a known self-tribute omni-negate on the opponent's turn,
            // Crown's chain limit prevents monster responses; successful resolution
            // locks attacks, effects and tribute. Do not use it proactively on our
            // OTK turn because it also grants protection.
            if (!Own && Quiet && Bot.HasInMonstersZone(CardId.Zero) && CanSplit)
            {
                ClientCard negate = Enemy.GetMonsters().FirstOrDefault(m => m.IsCode(61257789) &&
                    Threat(m) && !crownProtected.Contains(m));
                if (negate != null)
                {
                    pendingCrown = negate;
                    Logger.DebugWriteLine("[SkyStriker2026:react] Crown before committing Zero against recurring omni-negate");
                    return true;
                }
            }
            return false;
        }
        private bool Anchor()
        {
            if (!Open) return false;
            ClientCard c = EnemyChain;
            if (CanAnchor(c) && c.Location == CardLocation.MonsterZone)
            {
                pendingAnchor = c;
                // Stealing on the opponent's turn is useful only when a material or
                // attack needs denying; do not block our own remaining Striker spells.
                stealAnchor = !Own && Spells >= 3 && (SurvivalRisk() || EngineHub(c) &&
                    !Bot.GetSpells().Any(z => z != Card && z.IsCode(CardId.WidowAnchor, CardId.Linkage)));
                return true;
            }
            if (DangerousAttacker(Enemy.BattlingMonster) && CanAnchor(Enemy.BattlingMonster) && Spells >= 3)
            {
                pendingAnchor = Enemy.BattlingMonster;
                stealAnchor = true;
                Logger.DebugWriteLine("[SkyStriker2026:defend] Anchor steals attacking monster");
                return true;
            }
            if (Main1 && Quiet && Spells >= 3 && Enemy.GetMonsterCount() > 0 &&
                Enemy.GetMonsters().Any(m => Threat(m) && !crownProtected.Contains(m) &&
                    (m.Attack >= 1800 || Enemy.GetMonsterCount() == 1)) && !ImmediateRoute())
            {
                // Stealing turns off Engage and Linkage; do it only for immediate damage or a usable link pair.
                bool lethal = Enemy.GetMonsterCount() == 1 && Enemy.GetMonsters().Any(m => Threat(m) && m.Attack +
                    Bot.GetMonsters().Where(a => a.IsAttack()).Sum(a => Math.Max(0, a.Attack)) >= Enemy.LifePoints);
                if (!lethal && (Ace == null || Ace.IsCode(CardId.Zero) || !Ready(CardId.Zeke))) return false;
                pendingAnchor = Enemy.GetMonsters().Where(m => CanAnchor(m) &&
                    (lethal || RemovalPriority(m) >= 65))
                    .OrderByDescending(RemovalPriority).ThenByDescending(m => m.Attack).FirstOrDefault();
                stealAnchor = true;
                return pendingAnchor != null;
            }
            return false;
        }
        // Choose removal before paying for temporary suppression when a single
        // face-up blocker can be removed by an available Fallen. This is a
        // preference, not a claim that every unknown monster is destructible.
        // Distinguish a live disruptive effect from a monster merely having
        // EFFECT type. Use the shared public-card classifications first.
        // Public effect categories from bundled card scripts, not opponent deck identity.
        // Classify public, script-verified effect capabilities. These are
        // card properties, never an assumption about an opponent's deck.
        private bool EngineHub(ClientCard c)
        {
            return Threat(c) && c.IsCode(63436931, 73542331, 95474755, 7511613,
                34909328, 9603252, 69964858, 22623509, 7656689, 84523092,
                21522601, 62318994, 67680512, 80453041);
        }

        private bool CanAnchor(ClientCard c)
        {
            return Threat(c) && CompatibleRemoval(c, RemovalMethod.Negate, false, true) && !PendingNegation(c);
        }

        private int EnemyAttackPressure()
        {
            return Enemy.GetMonsters().Where(c => c.IsFaceup() &&
                !crownProtected.Contains(c) && (c.IsAttack() || c.IsMonsterAttackWhileInDefPos()) &&
                !borrowedMonsters.Contains(c)).Sum(c => Math.Max(0, c.GetAttackPower()));
        }

        private bool SurvivalRisk()
        {
            int pressure = EnemyAttackPressure();
            // Gross visible pressure, not guaranteed damage: bodies, replay,
            // revival and unknown attack restrictions can change the result.
            return pressure >= Math.Max(1500, Bot.LifePoints - 1500) ||
                Bot.LifePoints <= 2500 && pressure >= 1500;
        }

        private bool DangerousAttacker(ClientCard c)
        {
            return !Own && Bot.UnderAttack && c != null && c == Enemy.BattlingMonster &&
                c.Controller == 1 && c.IsFaceup() && !crownProtected.Contains(c) &&
                !AlreadyCovered(c) && (Bot.BattlingMonster == null ||
                c.GetAttackPower() >= Power(Bot.BattlingMonster) || SurvivalRisk());
        }

        private bool SpellNegator(ClientCard c)
        {
            return Threat(c) && !crownProtected.Contains(c) && !spellNegateUsed.Contains(c) &&
                !baronneUsed.Contains(c) && c.IsCode(89604813, 12381100, 21123811, 84815190,
                    27548199, 63767246, 61257789, 33198837, 99916754, 70636044, 37818794);
        }

        private int SpellNegateCount()
        {
            return Enemy.GetMonsters().Count(SpellNegator);
        }

        private int DropletCostValue(ClientCard c)
        {
            if (c == null || c == Card || c.IsCode(CardId.Token)) return 10000;
            if (c.Location == CardLocation.SpellZone && c.IsSpell() && !PersistentSpellTrap(c) &&
                Duel.CurrentChainInfo.Any(x => x.ActivatePlayer == 0 && x.RelatedCard == c))
                return -20;
            if (c.IsCode(CardId.Raye, CardId.Roze, CardId.HornetDrones, CardId.Rota))
            {
                // Reserve independent routes even when a different starter is
                // present; that route may be the one that survives a negate.
                if (c.IsCode(CardId.Raye, CardId.Roze) && Bot.Hand.Any(x => x != c && x.IsCode(c.Id))) return 35;
                return 10000;
            }
            if (c.IsCode(CardId.Engage, CardId.Linkage)) return 10000;
            if (c.IsMonster() && c.Location == CardLocation.MonsterZone) return 10000;
            if (c.IsCode(CardId.WidowAnchor, CardId.Crown, CardId.Fallen, CardId.Lemnisgate) &&
                Bot.Hand.Count(x => x.IsCode(c.Id)) < 2) return 100;
            if (c.IsCode(CardId.Droplet) && Bot.Hand.Count(x => x.IsCode(c.Id)) > 1) return 30;
            return CostValue(c);
        }

        private List<ClientCard> DropletCosts()
        {
            return LimitDropletCosts(Bot.Hand.Concat(Bot.GetSpells()).Where(c => c != Card &&
                DropletCostValue(c) < 90));
        }

        private List<ClientCard> LimitDropletCosts(IEnumerable<ClientCard> cards)
        {
            // Multiple individually affordable copies are not necessarily
            // affordable together. Always leave one copy of each starter.
            var result = new List<ClientCard>();
            foreach (var c in cards.OrderBy(DropletCostValue))
            {
                if (c.IsCode(CardId.Raye, CardId.Roze) &&
                    result.Count(x => x.Id == c.Id) >= Bot.Hand.Count(x => x.Id == c.Id) - 1) continue;
                result.Add(c);
            }
            return result;
        }

        private bool CheapSpellBait()
        {
            // Only defer a breaker for a bait which a handler can actually play.
            return Has(CardId.Upstart) && DefaultCheckWhetherBotCanDraw() ||
                !normalUsed && !Has(CardId.Raye) && Has(CardId.Rota) && Has(CardId.Engage) &&
                    Bot.HasInDeck(CardId.Raye, CardId.Roze) ||
                Open && Has(CardId.Engage) && DefaultCheckWhetherBotCanSearch() &&
                    (Has(CardId.HornetDrones) || !normalUsed && Has(CardId.Raye));
        }

        private bool LiveDisruptor(ClientCard c)
        {
            return Threat(c) && (c.IsFloodgate() || c.IsMonsterShouldBeDisabledBeforeItUseEffect() ||
                SpellNegator(c) || EngineHub(c) || c.IsCode(50954680, 44508094, 26268488));
        }

        private bool BattleProtected(ClientCard c)
        {
            if (c == null) return false;
            if (crownProtected.Contains(c)) return true;
            if (c.IsCode(78371393, 4779091, 31764700, 90829280, 80453041, 47172959) &&
                Enemy.GetSpells().Any(x => x.IsCode(65261141) && x.IsFaceup() && !x.IsDisabled())) return true;
            return !c.IsDisabled() && (c.IsMonsterInvincible() || c.IsMonsterDangerous() ||
                c.IsCode(80453041, 78371393, 4779091, 31764700, 90829280, 47172959));
        }

        private bool SafeBattleRemoval(ClientCard c, int attack)
        {
            return c != null && c.IsFaceup() && !BattleProtected(c) && Power(c) < attack;
        }

        private int AvailableBattlePower()
        {
            int power = Bot.GetMonsters().Where(c => c.IsAttack() && (!Battle || !c.Attacked))
                .Select(c => Math.Max(0, c.Attack)).DefaultIfEmpty(0).Max();
            if (Main1 && (StarterInHand() || Ace != null))
            {
                if (Ready(CardId.Kagari)) power = Math.Max(power, KagariBaseDamage());
                if (Ready(CardId.Zero)) power = Math.Max(power, 2000);
                if (LiveLinkage && (Bot.HasInGraveyard(CardId.Raye) || Has(CardId.Raye) ||
                    Bot.HasInMonstersZone(CardId.Raye)))
                    power = Math.Max(power, Ready(CardId.Zero) ? 3000 : 2500);
            }
            return power;
        }

        private bool PendingEnemyFieldEffect(ClientCard c)
        {
            if (c == null) return false;
            if (c == EnemyChain) return true;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                var x = Duel.CurrentChainInfo[i];
                if (Duel.NegatedChainIndexList.Contains(i + 1) ||
                    Duel.SolvingChainIndex > 0 && i + 1 >= Duel.SolvingChainIndex) continue;
                if (x.ActivatePlayer == 1 && x.RelatedCard == c) return true;
            }
            return false;
        }

        private int RemovalPriority(ClientCard c)
        {
            if (c == null || c.Controller != 1 || crownProtected.Contains(c)) return 0;
            if (DangerousAttacker(c)) return 110;
            if (PendingEnemyFieldEffect(c) && (c.IsMonster() || PersistentSpellTrap(c))) return 100;
            if (c.IsFaceup() && !c.IsDisabled() && c.IsFloodgate()) return 95;
            if (c.IsMonster())
            {
                if (c.IsFacedown()) return Main1 ? 25 : 0;
                if (LiveDisruptor(c)) return 90;
                if (!Own && SurvivalRisk() && c.IsAttack() && c.Attack >= 1500) return 75;
                if (BattleProtected(c)) return 85;
                int power = AvailableBattlePower();
                if (power > 0 && Power(c) >= power) return 65;
                    if (!Own && c.Attack >= Bot.LifePoints) return 65;
                return 10;
            }
            // Unknown backrow is relevant only before our attacks, not as
            // free tempo on Main2. A spent persistent card can wait for its effect.
            return c.IsFacedown() ? (Main1 ? 20 : 0) : 15;
        }

        private bool NeedsProactiveSuppression(ClientCard c)
        {
            if (!Threat(c) || !CompatibleRemoval(c, RemovalMethod.Negate, false, false)) return false;
            if (LiveDisruptor(c) || BattleProtected(c)) return true;
            int power = AvailableBattlePower();
            return power > 0 && Power(c) >= power && c.IsAttack() && c.Attack / 2 < power;
        }

        private bool PreferFallenRemoval()
        {
            if (!Main1 || !Quiet || fallenSpent ||
                !Bot.HasInExtra(CardId.Albion) && !Bot.HasInExtra(CardId.Ecclesia)) return false;
            if (!Has(CardId.Fallen) && !Bot.GetSpells().Any(c => c.IsCode(CardId.Fallen) &&
                !setThisTurn.Contains(c) && !c.IsDisabled())) return false;
            var enemies = Enemy.GetMonsters();
            if (enemies.Count != 1 || !UsefulRemoval(enemies[0], false)) return false;
            var blocker = enemies[0];
            if (RemovalPriority(blocker) < 65 || blocker.IsShouldNotBeTarget() || blocker.IsShouldNotBeSpellTrapTarget()) return false;
            // Preserve the option to suppress a known live omni-negate before
            // removal if a monster cost can actually block its response.
            if (SpellNegator(blocker)) return false;
            return true;
        }

        private bool Droplet()
        {
            var costs = DropletCosts();
            if (costs.Count == 0) return false;
            var active = EnemyChain;
            bool reactive = Threat(active) && active.Location == CardLocation.MonsterZone &&
                CompatibleRemoval(active, RemovalMethod.Negate, false, false) && !PendingNegation(active);
            var problems = Enemy.GetMonsters().Where(c => NeedsProactiveSuppression(c) && !AlreadyCovered(c))
                .OrderByDescending(RemovalPriority).ToList();
            int counters = Enemy.GetMonsters().Count(c => SpellNegator(c) && c != active);
            bool monsterLock = costs.Any(c => c.IsMonster());
            if (reactive)
            {
                if (counters > 0 && !monsterLock && Own && !EngineHub(active) && !SurvivalRisk() &&
                    !Bot.GetMonsters().Any(Threatened) && !Bot.UnderAttack)
                {
                    Logger.DebugWriteLine("[SkyStriker2026:hold] Droplet: live secondary negate and no safe monster cost");
                    return false;
                }
                pendingDropletTarget = active;
                plannedDropletCount = 1;
                if (Own && Main1 && monsterLock)
                    plannedDropletCount = Math.Min(costs.Count, Math.Max(1, problems.Count + (problems.Contains(active) ? 0 : 1)));
                return true;
            }
            if (DangerousAttacker(Enemy.BattlingMonster) && Threat(Enemy.BattlingMonster) &&
                CompatibleRemoval(Enemy.BattlingMonster, RemovalMethod.Negate, false, false))
            {
                pendingDropletTarget = Enemy.BattlingMonster;
                plannedDropletCount = 1;
                Logger.DebugWriteLine("[SkyStriker2026:defend] Droplet reduces dangerous attack");
                return true;
            }
            if (!Main1 || !Quiet || ImmediateRoute() || problems.Count == 0) return false;
            var through = FinishThroughBattle();
            if (through != null && through.Damage >= Enemy.LifePoints) return false;
            if (PreferFallenRemoval()) return false;
            if (SpellNegateCount() > 0 && !monsterLock &&
                (CheapSpellBait() || Has(CardId.Crown) ||
                 Has(CardId.Engage) && !normalUsed && Has(CardId.Raye) && Bot.GetMonsterCount() == 0))
            {
                Logger.DebugWriteLine("[SkyStriker2026:hold] Droplet: preserve breaker until spell negate is baited");
                return false;
            }
            pendingDropletTarget = problems[0];
            plannedDropletCount = monsterLock ? Math.Min(costs.Count, problems.Count) : 1;
            return true;
        }

        // Ordinary Spells/Traps resolve even if destroyed or bounced; do not
        // mistake removal for negation. Persistent cards are different.
        private bool PersistentSpellTrap(ClientCard c)
        {
            return c.HasType(CardType.Continuous) || c.HasType(CardType.Field) ||
                c.HasType(CardType.Equip) || c.HasType(CardType.Pendulum);
        }

        private bool PendingNegation(ClientCard c)
        {
            if (c == null) return false;
            // A lower chain link cannot negate an effect which resolves
            // before it. Locate the latest activation of the card.
            int activation = -1;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
                if (Duel.CurrentChainInfo[i].ActivatePlayer == 1 &&
                    Duel.CurrentChainInfo[i].RelatedCard == c && PendingLink(i)) activation = i;
            return NegationAbove(c, activation);
        }

        private bool NegationAbove(ClientCard c, int activation)
        {
            if (c == null) return false;
            for (int i = activation + 1; i < Duel.CurrentChainInfo.Count; i++)
            {
                var x = Duel.CurrentChainInfo[i];
                if (x.ActivatePlayer != 0 || Duel.NegatedChainIndexList.Contains(i + 1) ||
                    Duel.SolvingChainIndex > 0 && i + 1 >= Duel.SolvingChainIndex) continue;
                if (x.IsActivateCode(CardId.WidowAnchor) &&
                    (c == pendingAnchor || x.Targets != null && x.Targets.Contains(c))) return true;
                if (x.IsActivateCode(CardId.Droplet) && c == pendingDropletTarget ||
                    x.IsActivateCode(CardId.Crown) && c == pendingCrown) return true;
                if (x.IsActivateCode(CardId.Crossout) && pendingCrossoutLink > 0 &&
                    pendingCrossoutLink <= Duel.CurrentChainInfo.Count &&
                    Duel.CurrentChainInfo[pendingCrossoutLink - 1].RelatedCard == c) return true;
            }
            return false;
        }

        private bool AlreadyCovered(ClientCard c)
        {
            if (c == null) return false;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                ChainInfo x = Duel.CurrentChainInfo[i];
                if (x.ActivatePlayer != 0 || Duel.NegatedChainIndexList.Contains(i + 1)) continue;
                // During resolution only lower links still have to resolve.
                if (Duel.SolvingChainIndex > 0 && i + 1 >= Duel.SolvingChainIndex) continue;
                if (x.IsActivateCode(CardId.Fallen, CardId.Ecclesia, CardId.Zero, CardId.Amatsu, CardId.Azalea, CardId.Zeke, CardId.WidowAnchor) &&
                    x.Targets != null && x.Targets.Contains(c)) return true;
                if (x.IsActivateCode(CardId.Droplet) && c == pendingDropletTarget ||
                    x.IsActivateCode(CardId.Crown) && c == pendingCrown ||
                    x.IsActivateCode(CardId.WidowAnchor) && c == pendingAnchor) return true;
                if (x.IsActivateCode(CardId.Crossout) && pendingCrossoutLink > 0 &&
                    pendingCrossoutLink <= Duel.CurrentChainInfo.Count &&
                    Duel.CurrentChainInfo[pendingCrossoutLink - 1].RelatedCard == c) return true;
            }
            return false;
        }

        // The intended operation and its source matter more than threat rank.
        // These properties come from the bundled Lua scripts, not opponent
        // deck labels. Unknown/conditional protections are not guaranteed.
        private enum RemovalMethod { Destroy, Bounce, Banish, Send, Negate, Control }

        private bool EffectImmune(ClientCard c, bool monsterSource)
        {
            if (c == null || !c.IsFaceup()) return false;
            if (crownProtected.Contains(c)) return true;
            if (c.IsDisabled()) return false;
            if (c.IsCode(86221741, 11738489, 54082269) ||
                c.IsCode(42632209) && c.Sequence >= 5) return true;
            if (monsterSource && c.HasSetcode(0x145) && Enemy.GetMonsters().Any(m =>
                m.IsCode(51522296) && m.IsFaceup() && !m.IsDisabled())) return true;
            return false;
        }

        private bool EffectDestructionProtected(ClientCard c)
        {
            return c != null && c.IsFaceup() && !c.IsDisabled() &&
                c.IsCode(55410871, 20654247, 37818794, 94977269, 98630720);
        }

        private bool CompatibleRemoval(ClientCard c, RemovalMethod method, bool monsterSource, bool targets)
        {
            if (c == null || c.Controller != 1 || EffectImmune(c, monsterSource)) return false;
            if (c.Location != CardLocation.MonsterZone && c.Location != CardLocation.SpellZone) return false;
            if (method == RemovalMethod.Destroy && EffectDestructionProtected(c)) return false;
            if (targets && c.IsFaceup() && (c.IsShouldNotBeTarget() ||
                (monsterSource ? c.IsShouldNotBeMonsterTarget() : c.IsShouldNotBeSpellTrapTarget()))) return false;
            return true;
        }

        private bool ZeroDestroyTarget(ClientCard c)
        {
            return CompatibleRemoval(c, RemovalMethod.Destroy, true, false) && !AlreadyCovered(c);
        }

        private bool UsefulRemoval(ClientCard c, bool bounce)
        {
            if (!CompatibleRemoval(c, bounce ? RemovalMethod.Bounce : RemovalMethod.Destroy, false, !bounce) ||
                AlreadyCovered(c)) return false;
            if (c.Location == CardLocation.MonsterZone)
                return c.IsFaceup() || Own && bounce;
            if (c.Location != CardLocation.SpellZone) return false;
            if (c.IsFacedown()) return Main1 && bounce;
            if (!PersistentSpellTrap(c)) return false;
            // Returning a Field Spell on its controller's turn lets them replay it.
            if (bounce && !Own && c.HasType(CardType.Field)) return false;
            return true;
        }

        private List<ClientCard> RemovalTargets(bool bounce)
        {
            return Enemy.GetMonsters().Concat(Enemy.GetSpells()).Where(c => UsefulRemoval(c, bounce)).ToList();
        }

        private bool Fallen()
        {
            if (fallenSpent || DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (!Quiet && EnemyChain == null) return false; // never add blind CL3 to our own disruption
            if (!Main1 && EnemyChain == null && Own) return false;
            // Don't destroy a spent search spell (e.g. Tenki) in Draw/Standby
            // merely because it remains face-up. Save the interaction for a live effect.
            if (!Own && Quiet && !RemovalTargets(false).Any(c => RemovalPriority(c) >= 65)) return false;
            if (!Bot.HasInExtra(CardId.Albion) && !Bot.HasInExtra(CardId.Ecclesia)) return false;
            // Preserve this disruption for an actual board card rather than CL1 draw/search.
            if (RemovalTargets(false).Count == 0)
            {
                if (EnemyChain != null) Logger.DebugWriteLine("[SkyStriker2026:hold] Fallen has no useful destruction target");
                return false;
            }
            if (Own && Quiet && ImmediateRoute()) return false;
            var through = FinishThroughBattle();
            if (through != null && through.Damage >= Enemy.LifePoints && Quiet) return false;
            if (!RemovalTargets(false).Any(c => RemovalPriority(c) >= 65))
            {
                Logger.DebugWriteLine("[SkyStriker2026:hold] Fallen: no urgent blocker; preserve disruption");
                return false;
            }
            return true;
        }
        private bool Ecclesia() { return Main && Quiet && Card.Location == CardLocation.Grave && Enemy.GetFieldCount() > 0; }
        private bool Albion() { return Card.Location == CardLocation.Grave && Duel.Phase == DuelPhase.End; }
        private bool Amatsu()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Desc(CardId.Amatsu, 0))
                return EnemyChain != null && !AlreadyCovered(EnemyChain) &&
                    (EngineHub(EnemyChain) || SpellNegator(EnemyChain) || Bot.GetMonsters().Any(Threatened) ||
                     Bot.HasInGraveyard(CardId.Raye) && !rayeReviveSpent);
            return Desc(CardId.Amatsu, 1) && Enemy.GetFieldCount() > 0 &&
                (!Own && DangerousAttacker(Enemy.BattlingMonster) || Own && !ImmediateRoute());
        }
        private bool Zeke() { return !DefaultCheckWhetherCardIsNegated(Card) &&
            Enemy.GetMonsters().Any(c => c.IsFaceup() && LinkRemovalTarget(c)) && Desc(CardId.Zeke, 0); }
        private bool Camellia() { return !DefaultCheckWhetherCardIsNegated(Card) &&
            (Card.Location != CardLocation.Grave || Enemy.GetMonstersInMainZone().Count < 5 &&
                Enemy.GetMonsters().Any(c => LinkRemovalTarget(c) && CompatibleRemoval(c, RemovalMethod.Send, true, true))); }
        private bool Azalea()
        {
            return !DefaultCheckWhetherCardIsNegated(Card) && (Desc(CardId.Azalea, 1) ?
                Enemy.BattlingMonster != null && CompatibleRemoval(Enemy.BattlingMonster, RemovalMethod.Destroy, true, false) :
                Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c => CompatibleRemoval(c, RemovalMethod.Destroy, true, true)));
        }
        private bool Typhon()
        {
            return !DefaultCheckWhetherCardIsNegated(Card) &&
                Enemy.GetMonsters().Any(c => CompatibleRemoval(c, RemovalMethod.Bounce, true, false));
        }

        private bool RescueBackrow(ClientCard c)
        {
            if (c == null || c.Controller != 0 || c.Location != CardLocation.SpellZone ||
                !c.IsFacedown() || c.IsCode(CardId.Lemnisgate)) return false;
            for (int i = 0; i < Duel.CurrentChainInfo.Count; i++)
            {
                var x = Duel.CurrentChainInfo[i];
                if (x.ActivatePlayer != 1 || Duel.NegatedChainIndexList.Contains(i + 1) ||
                    Duel.SolvingChainIndex > 0 && i + 1 >= Duel.SolvingChainIndex) continue;
                if (x.IsActivateCode(18144506) || // Harpie's Feather Duster
                    x.IsActivateCode(5318639, 43898403, 8267140) && x.Targets != null && x.Targets.Contains(c))
                    return true; // MST, Twin Twisters, Cosmic Cyclone
            }
            return false;
        }

        private int LemnisgateBouncePriority(ClientCard c)
        {
            if (!RescueBackrow(c)) return RemovalPriority(c);
            if (c.IsCode(CardId.Fallen, CardId.Linkage)) return 120;
            if (c.IsCode(CardId.WidowAnchor, CardId.Droplet, CardId.Crown)) return 115;
            return 105;
        }

        private bool WorthLemnisgateBounce(ClientCard c)
        {
            if (RescueBackrow(c)) return true;
            return UsefulRemoval(c, true) &&
                (RemovalPriority(c) >= 65 || Main1 && lemnisgateLethalClear && c.IsFacedown());
        }

        private bool Lemnisgate()
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Card.Location == CardLocation.Grave)
            {
                // Banishing a recyclable quick-play is an actual resource cost.
                // Only take the link summon if it immediately removes a serious
                // opposing body; do not convert a freshly split Raye/Roze on an empty board.
                if (Own || !Ready(CardId.Zeke) || Bot.GetMonsterCount() < 2 ||
                    !Bot.GetMonsters().Any(c => IsAce(c) && !c.IsCode(CardId.Zero)) ||
                    !Enemy.GetMonsters().Any(c => c.IsFaceup() && RemovalPriority(c) >= 65 &&
                        !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())) return false;
                lemnisgateGraveLink = CardId.Zeke;
                return true;
            }
            // Main2 bounce of a replayable card is normally a resource loss.
            // Keep Lemnisgate set for an actual opposing play. Its GY effect
            // is handled separately above.
            var rescue = Bot.GetSpells().Where(RescueBackrow).ToList();
            if (rescue.Count > 0)
            {
                int available = Math.Min(Bot.Graveyard.Count(IsAce), Bot.Graveyard.Count(SkySpell));
                if (available >= 2)
                {
                    recyclePairs = rescue.Count >= 2 && available >= 3 ? 3 : 2;
                    recycleClicks = 0;
                    Logger.DebugWriteLine("[SkyStriker2026:react] Lemnisgate rescue threatened backrow");
                    return true;
                }
            }
            if (Own && (!Main1 || ImmediateRoute())) return false;
            var through = FinishThroughBattle();
            if (through != null && through.Damage >= Enemy.LifePoints && Quiet) return false;
            // Do not spend the bounce merely because the opponent has a body.
            // Let them commit a play, unless a floodgate or attack needs an answer now.
            if (!Own && Quiet && !Bot.UnderAttack && !SurvivalRisk() &&
                !RemovalTargets(true).Any(c => c.IsFaceup() && !c.IsDisabled() && c.IsFloodgate()))
                return false;
            if (!Quiet && EnemyChain == null) return false;
            if (Duel.CurrentChainInfo.Any(x => x.ActivatePlayer == 0 && x.IsActivateCode(CardId.Kagari, CardId.Zero)))
                return false;
            bool lethalClear = false;
            var targets = RemovalTargets(true).Where(c => RemovalPriority(c) >= 65).ToList();
            // A pre-battle set card is worth bouncing only when the resulting
            // known direct route can finish; do not recycle just to clear space.
            if (Own && Main1 && targets.Count == 0)
            {
                var potential = FinishAfterRecycle(2);
                if (potential != null && potential.Damage >= Enemy.LifePoints)
                {
                    targets = RemovalTargets(true).Where(c => c.IsFacedown()).ToList();
                    lethalClear = targets.Count > 0;
                }
            }
            int usefulTargets = targets.Count;
            // Do not activate merely to recycle when the only removal target is transient
            // or already covered by an earlier chain link.
            if (usefulTargets == 0)
            {
                if (EnemyChain != null) Logger.DebugWriteLine("[SkyStriker2026:hold] Lemnisgate has no useful enemy bounce target");
                return false;
            }
            int monsters = Bot.Graveyard.Count(IsAce);
            int spells = Bot.Graveyard.Count(SkySpell);
            int pairs = Math.Min(monsters, spells);
            if (pairs < 2 || Own && !Quiet) return false;
            // 4 cards -> one bounce, 6 cards -> two. In Main1 compare the
            // resulting lethal with the same resources that the selector will return.
            recyclePairs = Math.Min(pairs, usefulTargets >= 2 && pairs >= 3 ? 3 : 2);
            if (Main1 && recyclePairs == 3 && Enemy.GetMonsterCount() <= 1)
            {
                var two = FinishAfterRecycle(2);
                var three = FinishAfterRecycle(3);
                if (two != null && (two.Damage >= Enemy.LifePoints ||
                    three != null && two.Damage > three.Damage))
                {
                    recyclePairs = 2;
                    Trace("Lemnisgate conserve third pair; projected damage=" + two.Damage);
                }
                else if (Has(CardId.Engage) && Spells - 2 + 1 >= 3 && Spells - 3 + 1 < 3)
                    recyclePairs = 2;
            }
            recycleClicks = 0;
            lemnisgateLethalClear = lethalClear;
            return true;
        }

        private int CostValue(ClientCard c)
        {
            if (c.IsCode(CardId.Raye, CardId.Linkage, CardId.Engage))
            {
                if (Bot.Hand.Count(x => x.Id == c.Id) > 1) return 85;
                return 1000;
            }
            if (c.IsCode(CardId.HornetDrones) && !Has(CardId.Raye) && !Has(CardId.Rota) &&
                !Has(CardId.Engage) && !LiveLinkage) return 1000;
            if (c.IsCode(CardId.Roze, CardId.Rota, CardId.Lemnisgate, CardId.WidowAnchor)) return 95;
            if (IsAceLink(c)) return 1000;
            if (c.IsCode(CardId.Vision, CardId.Upstart, CardId.PotOfDesires, CardId.Talent)) return 15;
            if (c.IsCode(CardId.Droplet, CardId.Crown, CardId.Crossout, CardId.Fallen) &&
                Bot.Hand.Count(x => x.Id == c.Id) > 1) return 20;
            if (c.IsMonster()) return 65;
            return 60;
        }

        private List<int> SearchOrder(bool zero, bool kagari, bool shizuku)
        {
            List<int> ids = new List<int>();
            if (Battle && (zero || kagari) && RecoveryForLethal(zero ? CardId.Zero : CardId.Kagari))
            {
                // If the current Linkage already supports the remaining lethal route,
                // preserve Engage follow-up; otherwise recover Linkage for another attack.
                ids.Add(CardId.Linkage);
                ids.Add(CardId.Engage);
            }
            if (!zero && !kagari && !shizuku && Main1 && Duel.Turn > 1 &&
                Enemy.GetMonsterCount() == 0 && Open && Ace != null && Bot.HasInDeck(CardId.Linkage))
            {
                var n = FinishSnapshot();
                if (n != null)
                {
                    var before = FinishChoose(n, 13);
                    var after = n.Copy(); after.DeckLinks--; after.Links++; after.Spells++;
                    if (before.Damage < n.LP && FinishChoose(after, 13).Damage > before.Damage)
                        ids.Add(CardId.Linkage);
                }
            }
            if (zero && Main1 && Duel.Turn > 1 && Enemy.GetMonsterCount() == 0 &&
                RecoveryForLethal(CardId.Zero)) ids.Add(CardId.Linkage);
            if (Enemy.GetMonsters().Any(c => CanAnchor(c) && (LiveDisruptor(c) || SurvivalRisk())) &&
                !Bot.HasInHandOrInSpellZone(CardId.WidowAnchor) &&
                (Main1 && Spells >= 3 || shizuku && SurvivalRisk()))
                ids.Add(CardId.WidowAnchor);
            if (Enemy.GetMonsters().Count(c => c.IsFaceup() && RemovalPriority(c) >= 65) >= 2 &&
                Bot.Graveyard.Count(IsAce) >= 2 && Bot.Graveyard.Count(SkySpell) >= 2 &&
                !Bot.HasInHandOrInSpellZone(CardId.Lemnisgate)) ids.Add(CardId.Lemnisgate);
            if (shizuku && Ready(CardId.Zero) && !LiveLinkage && SpellNegateCount() == 0) ids.Add(CardId.Linkage);
            if (!Has(CardId.Raye) && !Bot.HasInMonstersZone(CardId.Raye) &&
                Bot.GetMonsterCount() == 0 && !kagari && !zero && !shizuku) ids.Add(CardId.Raye);
            if (zero || kagari) ids.Add(CardId.Engage);
            if (kagari && Main && !LiveLinkage && !Has(CardId.Engage) &&
                !Has(CardId.Raye) && !Has(CardId.Roze) && !Has(CardId.Rota) &&
                Ready(CardId.Zero) && Bot.HasInGraveyard(CardId.HornetDrones))
                ids.Add(CardId.HornetDrones);
            if (Main1 && Duel.Turn > 1 && Enemy.GetMonsters().Any(c => c.IsFacedown()) &&
                !Bot.HasInHandOrInSpellZone(CardId.Lemnisgate) &&
                Bot.Graveyard.Count(IsAce) >= 2 && Bot.Graveyard.Count(SkySpell) >= 2)
                ids.Add(CardId.Lemnisgate);
            if (Main1 && Duel.Turn > 1 && Enemy.GetMonsters().Any(Threat) &&
                !Bot.HasInHandOrInSpellZone(CardId.WidowAnchor) && !ImmediateRoute())
                ids.Add(CardId.WidowAnchor);
            if (Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2)
                if (!Bot.HasInHandOrInSpellZone(CardId.Lemnisgate)) ids.Add(CardId.Lemnisgate);
            if (!LiveLinkage) ids.Add(CardId.Linkage);
            if (!Has(CardId.Raye) && !Bot.HasInMonstersZone(CardId.Raye) && !zero && !kagari && !shizuku)
                ids.Add(CardId.Raye);
            ids.AddRange(new[] { CardId.Engage, CardId.WidowAnchor, CardId.Lemnisgate, CardId.Linkage, CardId.HornetDrones, CardId.Raye, CardId.Roze });
            return ids.Distinct().ToList();
        }

        private IList<ClientCard> Pick(IList<ClientCard> cards, IEnumerable<ClientCard> ordered, int min, int max, int desired = 1)
        {
            List<ClientCard> chosen = ordered.Where(c => c != null && cards.Contains(c)).Distinct().Take(Math.Min(max, Math.Max(min, desired))).ToList();
            return chosen.Count >= min ? chosen : null;
        }
        private IList<ClientCard> ById(IList<ClientCard> cards, IEnumerable<int> ids, int min, int max)
        {
            List<int> order = ids.Distinct().ToList();
            return Pick(cards, cards.OrderBy(c => order.Contains(c.Id) ? order.IndexOf(c.Id) : int.MaxValue), min, max);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            ChainInfo x = Duel.GetCurrentSolvingChainInfo() ?? Duel.CurrentChainInfo.LastOrDefault();
            if (hint == HintMsg.Discard && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Hand))
                return Pick(cards, cards.OrderBy(CostValue), min, max, min);
            if (x == null || x.ActivatePlayer != 0) return base.OnSelectCard(cards, min, max, hint, cancelable);
            int id = x.ActivateId;
            if (id == CardId.Linkage)
            {
                if (hint == HintMsg.ToGrave) return Pick(cards, cards.OrderBy(c => c == linkageFuel ? -1 : CostValue(c)), min, max);
                if (hint == HintMsg.SpSummon) return ById(cards, new[] { linkageTarget, CardId.Kagari, CardId.Zero, CardId.Hayate, CardId.Shizuku, CardId.Amatsu }, min, max);
            }
            if (id == CardId.Raye && hint == HintMsg.SpSummon)
                return ById(cards, new[] { tagTarget, CardId.Zero, CardId.Hayate, CardId.Kagari, CardId.Shizuku, CardId.Amatsu }, min, max);
            if (id == CardId.Zero && hint == HintMsg.Destroy && plannedClearRoze)
            {
                var roze = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(CardId.Roze));
                if (roze != null) return Pick(cards, new[] { roze }, min, max);
            }
            if (id == CardId.Zero && hint == HintMsg.Destroy)
            {
                var valid = cards.Where(ZeroDestroyTarget).OrderByDescending(RemovalPriority).ThenByDescending(Power).ToList();
                if (valid.Count >= min && valid.Count > 0) return Pick(cards, valid, min, max);
                if (cancelable || min == 0) return new List<ClientCard>();
                // Mandatory selection: avoid destroying our own resources if a
                // previously compatible enemy disappeared during resolution.
                return Pick(cards, cards.OrderByDescending(c => c.Controller == 1).ThenBy(CostValue), min, max);
            }
            if (id == CardId.Zero && cards.All(c => c.IsCode(CardId.Raye, CardId.Roze) &&
                (c.Location == CardLocation.Deck || c.Location == CardLocation.Grave)))
            {
                List<ClientCard> pair = new List<ClientCard>();
                ClientCard r = cards.FirstOrDefault(c => c.IsCode(CardId.Raye) && c.Location == CardLocation.Grave) ?? cards.FirstOrDefault(c => c.IsCode(CardId.Raye));
                ClientCard z = cards.FirstOrDefault(c => c.IsCode(CardId.Roze) && c.Location == CardLocation.Grave) ?? cards.FirstOrDefault(c => c.IsCode(CardId.Roze));
                if (r != null) pair.Add(r);
                if (z != null) pair.Add(z);
                return Pick(cards, pair, min, max, Math.Min(max, 2));
            }
            if ((id == CardId.Engage || id == CardId.Zero || id == CardId.Kagari || id == CardId.Shizuku) && hint == HintMsg.AddToHand)
            {
                var order = SearchOrder(id == CardId.Zero, id == CardId.Kagari, id == CardId.Shizuku);
                // For Zero, prefer the same-name Deck copy before depleting GY
                // attributes/Spell count; this matches the lethal simulation.
                if (id == CardId.Zero)
                    return Pick(cards, cards.OrderBy(c => order.Contains(c.Id) ? order.IndexOf(c.Id) : int.MaxValue)
                        .ThenBy(c => c.Location == CardLocation.Deck ? 0 : 1), min, max);
                return ById(cards, order, min, max);
            }
            if ((id == CardId.Hayate || id == CardId.Camellia) && hint == HintMsg.ToGrave && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Deck))
            {
                if (!Bot.HasInGraveyard(CardId.Raye) && !Has(CardId.Raye)) return ById(cards, new[] { CardId.Raye, CardId.Engage, CardId.Roze }, min, max);
                return ById(cards, new[] { CardId.Engage, CardId.Roze, CardId.Linkage, CardId.Lemnisgate }, min, max);
            }
            if (id == CardId.Vision && (hint == HintMsg.Discard || hint == HintMsg.ToGrave))
                return Pick(cards, cards.OrderBy(CostValue), min, max);
            if (id == CardId.Droplet)
            {
                if (hint == HintMsg.ToGrave)
                {
                    // Reacting to one activation needs one cost, unless another
                    // independent threat is deliberately being handled in Main1.
                    var safe = LimitDropletCosts(cards.Where(c => DropletCostValue(c) < 90));
                    dropletCount = Math.Min(max, Math.Max(min, Math.Min(Math.Max(1, plannedDropletCount), safe.Count)));
                    var ordered = safe.OrderBy(c => SpellNegateCount() > 0 && c.IsMonster() ? -100 : DropletCostValue(c));
                    return Pick(cards, ordered, min, max, dropletCount);
                }
                if (hint == HintMsg.OperateCard || hint == HintMsg.Disable)
                    return Pick(cards, cards.OrderByDescending(c => c == pendingDropletTarget).ThenByDescending(RemovalPriority).ThenByDescending(Power), min, max, Math.Max(min, dropletCount));
            }
            if (id == CardId.WidowAnchor && hint == HintMsg.Disable && pendingAnchor != null && cards.Contains(pendingAnchor))
                return Pick(cards, new[] { pendingAnchor }, min, max);
            if (id == CardId.Crossout && hint == HintMsg.Remove) return ById(cards, new[] { announceId }, min, max);
            if (id == CardId.Fallen)
            {
                if (hint == HintMsg.ToGrave) return ById(cards, new[] { CardId.Albion, CardId.Ecclesia }, min, max);
                if (hint == HintMsg.SpSummon) return Pick(cards, cards.OrderByDescending(c => c.Controller == 0 && c.IsCode(CardId.Raye)).ThenByDescending(c => c.Attack), min, max);
                if (hint == HintMsg.Destroy)
                    return Pick(cards, cards.Where(c => UsefulRemoval(c, false)).OrderByDescending(RemovalPriority)
                        .ThenByDescending(Power), min, max);
            }
            if (id == CardId.Albion) return ById(cards, new[] { CardId.Fallen }, min, max);
            if (id == CardId.Lemnisgate)
            {
                if (hint == HintMsg.ToDeck)
                {
                    if (max <= 1)
                    {
                        if (recycleClicks >= recyclePairs * 2 && min == 0 && cancelable) return new List<ClientCard>();
                        bool spell = recycleClicks % 2 == 0;
                        ClientCard next = cards.Where(c => spell ? c.IsSpell() : c.IsMonster()).OrderBy(RecycleValue).FirstOrDefault();
                        if (next == null) return null;
                        recycleClicks++;
                        return new List<ClientCard> { next };
                    }
                    int n = Math.Min(recyclePairs, Math.Min(cards.Count(c => c.IsSpell()), cards.Count(c => c.IsMonster())));
                    n = Math.Min(n, max / 2);
                    if (n * 2 < min) return null;
                    return Pick(cards, cards.Where(c => c.IsSpell()).OrderBy(RecycleValue).Take(n)
                        .Concat(cards.Where(c => c.IsMonster()).OrderBy(RecycleValue).Take(n)), min, max, n * 2);
                }
                if (hint == HintMsg.SpSummon) return ById(cards, new[] { lemnisgateGraveLink, CardId.Zeke, CardId.Amatsu, CardId.Kagari, CardId.Shizuku }, min, max);
            }
            if (id == CardId.Ecclesia && hint == HintMsg.ToDeck && cards.All(c => c.Controller == 0))
                return ById(cards, new[] { CardId.Albion }, min, max);
            if (hint == HintMsg.Destroy && cards.All(c => c.Controller == 0) &&
                (id == CardId.Amatsu || Bot.HasInMonstersZone(CardId.Amatsu) && cards.All(IsAceLink)))
                return Pick(cards, cards.OrderBy(c => c.IsCode(CardId.Amatsu) ? 0 : c.IsCode(CardId.Zero) ? 2 : 1), min, max);
            if (id == CardId.Crown && (hint == HintMsg.Faceup || hint == HintMsg.Disable))
            {
                ClientCard target = pendingCrown != null && cards.Contains(pendingCrown) ? pendingCrown : BestEnemy(cards);
                if (target != null) { pendingCrown = target; return Pick(cards, new[] { target }, min, max); }
            }
            if (id == CardId.Azalea && hint == HintMsg.Remove && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Grave))
                return Pick(cards, cards.OrderBy(CostValue), min, max);
            if (id == CardId.Camellia && hint == HintMsg.ToGrave && cards.Any(c => c.Controller == 1))
                return Pick(cards, cards.Where(c => c.Controller == 1).OrderByDescending(RemovalPriority).ThenByDescending(Power), min, max);
            if (id == CardId.Lemnisgate && hint == HintMsg.ReturnToHand)
            {
                var useful = cards.Where(WorthLemnisgateBounce).ToList();
                if (useful.Count >= min)
                    return Pick(cards, useful.OrderByDescending(LemnisgateBouncePriority).ThenByDescending(Power), min, max, Math.Min(useful.Count, Math.Max(1, recyclePairs * 2 / 3)));
                // The bounce is optional; OnSelectYesNo declines before this prompt if
                // no useful enemy target remains. Do not fall through to generic self-bounce.
                if (cancelable || min == 0) return new List<ClientCard>();
                Logger.DebugWriteLine("[SkyStriker2026:warn] mandatory bounce prompt without preferred enemy target");
                // A mandatory prompt cannot be cancelled. Prefer an enemy if offered.
                return Pick(cards, cards.OrderByDescending(c => c.Controller == 1).ThenBy(CostValue), min, max);
            }
            if (id == CardId.Typhon && hint == HintMsg.ReturnToHand)
                return Pick(cards, cards.OrderByDescending(c =>
                    CompatibleRemoval(c, RemovalMethod.Bounce, true, false)).ThenByDescending(RemovalPriority)
                    .ThenByDescending(c => c.Controller == 1), min, max);
            if ((id == CardId.Azalea || id == CardId.Amatsu) && hint == HintMsg.Destroy && cards.Any(c => c.Controller == 1))
                return Pick(cards, cards.OrderByDescending(c => CompatibleRemoval(c, RemovalMethod.Destroy, true, true))
                    .ThenByDescending(RemovalPriority).ThenByDescending(c => c.Controller == 1), min, max);
            if (id == CardId.Talent && cards.All(c => c.Controller == 1 && c.Location == CardLocation.MonsterZone))
                return Pick(cards, cards.OrderByDescending(c => CompatibleRemoval(c, RemovalMethod.Control, false, false))
                    .ThenByDescending(RemovalPriority).ThenByDescending(Power), min, max);
            if (id == CardId.Zero || id == CardId.Fallen || id == CardId.Ecclesia || id == CardId.Amatsu ||
                id == CardId.Azalea || id == CardId.Zeke || id == CardId.WidowAnchor ||
                id == CardId.Roze || id == CardId.Typhon || id == CardId.Lemnisgate || id == CardId.Talent)
            {
                ClientCard enemy = BestEnemy(cards);
                if (enemy != null) return Pick(cards, cards.Where(c => c.Controller == 1 && !crownProtected.Contains(c))
                    .OrderByDescending(c => c == enemy).ThenByDescending(Power), min, max, min);
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        private FinishPlan FinishAfterRecycle(int pairs)
        {
            if (Enemy.GetMonsterCount() > 1 || Enemy.GetMonsters().Any(c => !UsefulRemoval(c, true))) return null;
            var n = BuildFinishSnapshot(true);
            if (n == null) return null;
            var monsters = Bot.Graveyard.Where(IsAce).OrderBy(RecycleValue).Take(pairs).ToList();
            var spells = Bot.Graveyard.Where(SkySpell).OrderBy(RecycleValue).Take(pairs).ToList();
            if (monsters.Count != pairs || spells.Count != pairs) return null;
            n.Spells += 1 - pairs; // Lemnisgate itself enters GY after resolving
            // Its own field slot is not available as Linkage fuel after resolution.
            if (Card != null && Card.Location == CardLocation.SpellZone && n.Fuel > 0) n.Fuel--;
            foreach (var c in monsters)
                if (FinishIds.Contains(c.Id) && !summonedLinks.Contains(c.Id)) n.Mask |= FinishBit(c.Id);
            int links = spells.Count(c => c.IsCode(CardId.Linkage));
            n.GraveLinks -= links; n.DeckLinks += links;
            n.RayeGY = Bot.Graveyard.Any(c => c.IsCode(CardId.Raye) && !monsters.Contains(c));
            n.RozeGY = Bot.Graveyard.Any(c => c.IsCode(CardId.Roze) && !monsters.Contains(c));
            n.ZeroGY = Bot.Graveyard.Any(c => c.IsCode(CardId.Zero) && !monsters.Contains(c));
            var best = FinishChoose(n, 13);
            if (Has(CardId.Engage) && n.DeckLinks > 0 && !n.Bodies.Any(b => b.Main))
            {
                var q = n.Copy(); q.DeckLinks--; q.Links++; q.Spells++;
                var search = FinishWrap(FinishChoose(q, 12), "engage", CardId.Linkage, 0, false);
                if (BetterFinish(search, best, n.LP)) best = search;
            }
            return best;
        }

        private int RecycleValue(ClientCard c)
        {
            // Prefer spent links over keeping an exhausted extra deck; do not
            // strip the last LIGHT/DARK enabler or live Kagari recovery casually.
            if (c.IsCode(CardId.Raye, CardId.Roze))
                return Bot.Graveyard.Count(x => x.IsCode(c.Id)) == 1 ? 150 : 90;
            if (c.IsCode(CardId.Zero) && !Bot.HasInGraveyard(CardId.Roze) &&
                Bot.Graveyard.Count(x => x.IsCode(CardId.Zero)) == 1 && LiveLinkage)
                return 100;
            if (c.IsCode(CardId.Linkage, CardId.Engage))
                return Ready(CardId.Kagari) && Bot.Graveyard.Count(x => x.IsCode(c.Id)) == 1 ? 140 : 80;
            return c.IsMonster() ? 0 : 10;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == StringId(CardId.Zero, 2))
                return plannedClearRoze && Bot.HasInMonstersZone(CardId.Roze) ||
                    Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(ZeroDestroyTarget);
            if (desc == StringId(CardId.Lemnisgate, 1))
            {
                bool bounce = RemovalTargets(true).Any(WorthLemnisgateBounce) || Bot.GetSpells().Any(RescueBackrow);
                if (!bounce) Logger.DebugWriteLine("[SkyStriker2026:hold] decline optional Lemnisgate bounce; preserve own board");
                return bounce;
            }
            if (desc == StringId(CardId.WidowAnchor, 0)) return stealAnchor;
            if (desc == StringId(CardId.Roze, 2)) return Enemy.GetMonsters().Any(Threat);
            if (desc == StringId(CardId.Engage, 0)) return DefaultCheckWhetherBotCanDraw();
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int steal = options.IndexOf(StringId(CardId.Talent, 1));
            if (steal >= 0 && TalentStealTarget() != null)
            {
                Logger.DebugWriteLine("[SkyStriker2026:break] Talent take control for lethal or material");
                return steal;
            }
            int[] desired = { StringId(CardId.Vision, 2), StringId(CardId.Fallen, 1),
                StringId(CardId.Talent, 0), 1153 };
            foreach (int option in desired)
            {
                int index = options.IndexOf(option);
                if (index >= 0) return index;
            }
            return base.OnSelectOption(options);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone && (available & 0x60) != 0 &&
                new[] { CardId.Zero, CardId.Kagari, CardId.Hayate, CardId.Shizuku, CardId.Amatsu, CardId.Zeke, CardId.Camellia, CardId.Azalea }.Contains(cardId))
                return (available & 0x20) != 0 ? 0x20 : 0x40;
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (Own && positions.Contains(CardPosition.FaceUpAttack)) return CardPosition.FaceUpAttack;
            if (!Own && positions.Contains(CardPosition.FaceUpDefence)) return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        private bool CanProbeSetMonster(ClientCard attacker)
        {
            if (attacker == null || attacker.Attack < 1500 || probedSetThisTurn) return false;
            // One bounded probe, never a sequence of attacks into unknown DEF.
            // A revealed defender is public information; unseen identities are not.
            int knownDefense = Enemy.GetMonsters().Where(c => c.IsFaceup() && c.IsDefense())
                .Select(c => Math.Max(0, c.Defense)).DefaultIfEmpty(0).Max();
            if (knownDefense >= attacker.Attack || observedSetDefense >= attacker.Attack) return false;
            int sets = Enemy.GetMonsters().Count(c => c.IsFacedown());
            if (sets > 1 && attacker.Attack < 2500) return false;
            if (Bot.GetMonsters().Any(c => c.IsCode(CardId.Hayate) && c.IsAttack() && !c.Attacked)) return false;
            return sets > 0 && Bot.LifePoints > 3000 && (attacker.Attack >= 2000 ||
                sets == 1 && attacker.IsCode(CardId.Raye) && !rayeTagSpent && Ready(CardId.Hayate));
        }

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            var direct = attackers.FirstOrDefault(c => c.IsCode(CardId.Hayate) && c.CanDirectAttack && c.Attack >= Enemy.LifePoints);
            if (direct != null) return direct;
            var through = FinishThroughBattle();
            if (through != null && through.Damage >= Enemy.LifePoints)
            {
                var clear = attackers.FirstOrDefault(c => c.IsCode(through.Id) &&
                    defenders.Any(d => SafeBattleRemoval(d, c.Attack)));
                if (clear != null) return clear;
            }
            if (defenders.Any(c => c.IsFacedown() || BattleProtected(c)))
                return attackers.OrderByDescending(c => c.IsCode(CardId.Hayate) && c.CanDirectAttack)
                    .ThenByDescending(c => c.Attack).FirstOrDefault();
            return attackers.OrderBy(c => c.IsCode(CardId.Roze) ? 0 : c.IsCode(CardId.Raye) ? 1 : 2)
                .ThenByDescending(c => c.Attack).FirstOrDefault();
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if (defenders.Count == 0)
            {
                var plan = CurrentFinish();
                ClientCard a = plan != null && plan.Action == "attack" ?
                    attackers.FirstOrDefault(c => c.IsCode(plan.Id)) : null;
                if (a == null) a = OnSelectAttacker(attackers, defenders);
                if (a != null)
                {
                    if (plan != null) Trace("replan attack " + a.Id + " potential=" + plan.Damage);
                    return AI.Attack(a, null);
                }
            }
            return null;
        }

        private ClientCard SelectSafeBattleTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (attacker == null) return null;
            return defenders.Where(c => SafeBattleRemoval(c, attacker.Attack))
                .OrderByDescending(c => c.IsAttack() && attacker.Attack - Power(c) >= Enemy.LifePoints)
                .ThenByDescending(c => EngineHub(c) || SpellNegator(c))
                .ThenByDescending(RemovalPriority)
                .ThenBy(c => c.IsAttack() ? 0 : 1).ThenBy(Power).FirstOrDefault();
        }

        public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
        {
            ClientCard target = SelectSafeBattleTarget(attacker, defenders);
            if (attacker.IsCode(CardId.Hayate) && attacker.CanDirectAttack &&
                (attacker.Attack >= Enemy.LifePoints || target == null || defenders.Count > 1)) return AI.Attack(attacker, null);
            if (target != null) return AI.Attack(attacker, target);
            if (attacker.IsCode(CardId.Hayate) && attacker.CanDirectAttack) return AI.Attack(attacker, null);
            if (CanProbeSetMonster(attacker))
            {
                ClientCard set = defenders.FirstOrDefault(c => c.IsFacedown());
                if (set != null)
                {
                    probedSetThisTurn = true;
                    probeLifePoints = Bot.LifePoints;
                    observedSetDefense = attacker.Attack;
                    Logger.DebugWriteLine("[SkyStriker2026:battle] one bounded probe with ATK=" + attacker.Attack);
                    return AI.Attack(attacker, set);
                }
            }
            // No suicidal attack to manufacture a route. A face-down monster's DEF is unknown.
            return null;
        }

        public override bool OnSelectBattleDirectAttack(ClientCard attacker, bool preselectedAnswer)
        {
            if (attacker != null && attacker.IsCode(CardId.Hayate) && preselectedAnswer) return true;
            return base.OnSelectBattleDirectAttack(attacker, preselectedAnswer);
        }
    }
}
