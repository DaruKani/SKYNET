using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace Skynet.Game.AI.Strategy
{
    /// <summary>
    /// Game8 Raye and Linkage continuations, ranked one real offer at a time.
    /// A search, recovery or special summon is never credited before it resolves.
    /// </summary>
    public sealed class SkyStrikerStrategy
    {
        private const int Raye = 26077387, Roze = 37351133, Zero = 76072561, Kagari = 63288573;
        private const int Hayate = 8491308, Shizuku = 90673288, Zeke = 75147529;
        private const int Linkage = 9726840, Engage = 63166095, Anchor = 98338152;
        private const int Hornet = 52340444, Token = 52340445, Lemnisgate = 34433770;
        private const int Vision = 20508881, Fallen = 30271097, Albion = 87746184, Ecclesia = 78397661;
        private const int Rota = 32807846, Desires = 35261759, Upstart = 70368879, Droll = 94145021;
        private readonly Duel _duel;
        private readonly HashSet<int> _summoned = new HashSet<int>();
        private readonly HashSet<ClientCard> _set = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _attackLocked = new HashSet<ClientCard>();
        private readonly HashSet<ClientCard> _crowned = new HashSet<ClientCard>();
        private bool _enabled, _locked, _tagUsed, _zeroUsed, _visionUsed, _zekeBoost;
        private int _procedure;
        private int _recycled;
        private const int Ash = 14558127, MaxxC = 23434538, Belle = 73642296;
        private const int Ogre = 59438930, Crown = 98829635, Ultimate = 38817295, Shark = 51227866;
        private const int Typhon = 93039339, Azalea = 98462037, Camellia = 63013339;
        private const int CrystalWing = 50954680, ClearWing = 82044279, AssaultStardust = 61257789;
        private const int Laggia = 74294676, Bagooska = 90590303, Lightning = 56832966;
        private const int GustoGulldo = 65277087, GustoEgul = 91662792, Winda = 54455435, Sphreez = 29552709;
        private const int DarkSanctuary = 16625614, DestinyBoard = 94212438, SpiritShield = 8324284;
        private const int Avramax = 21887175, Savage = 27548199, Mst = 5318639;
        private const int SkullInvitation = 98139712, EternalSoul = 48680970, Swords = 72302403, XyzVeil = 96457619;
        private const int Kaina = 12421694, Amatsu = 25072579;

        public bool Active { get { return _enabled && Bot.DeckTrackingActive; } }

        private ClientField Bot { get { return _duel.Fields[0]; } }
        private ClientField Enemy { get { return _duel.Fields[1]; } }
        private bool Own { get { return _duel.Player == 0; } }
        private bool Main { get { return Own && _duel.Phase == DuelPhase.Main1; } }
        private bool Battle { get { return Own && _duel.Phase >= DuelPhase.BattleStart && _duel.Phase < DuelPhase.Main2; } }
        private bool Open { get { return !Bot.GetMonsters().Any(c => c.Sequence < 5); } }
        private bool Quiet { get { return _duel.CurrentChain.Count == 0; } }
        private bool LiveLinkage
        {
            get
            {
                return Bot.HasInHand(Linkage) || Bot.GetSpells().Any(c =>
                    c.Id == Linkage && c.IsFacedown() && !_set.Contains(c));
            }
        }

        public SkyStrikerStrategy(Duel duel)
        {
            _duel = duel;
        }

        public void Start()
        {
            _attackLocked.Clear();
            _enabled = Bot.DeckTrackingActive && Bot.HasInDeck(Raye) && Bot.HasInDeck(Linkage);
            NewTurn();
        }

        public void NewTurn()
        {
            // Kaina lasts through the end of the targeted player's turn.
            if (!Own) _attackLocked.Clear();
            _crowned.Clear();
            _summoned.Clear();
            _set.Clear();
            _locked = _tagUsed = _zeroUsed = _visionUsed = _zekeBoost = false;
            ClearProcedure();
        }

        public void ClearProcedure()
        {
            _procedure = 0;
            _recycled = 0;
        }

        public void ObserveSummons()
        {
            if (!Active) return;
            foreach (var card in _duel.SummoningCards.Where(c => c != null && c.Controller == 0))
                _summoned.Add(card.Id);
        }

        public void ObserveResolution(int index)
        {
            if (!Active || index < 1 || index > _duel.CurrentChainInfo.Count ||
                _duel.NegatedChainIndexList.Contains(index)) return;
            var link = _duel.CurrentChainInfo[index - 1];
            if (link.IsActivateCode(Droll)) _locked = true;
            if (link.ActivatePlayer == 1 && link.IsActivateCode(Kaina))
                foreach (var target in link.Targets.Where(m => m != null && Bot.GetMonsters().Contains(m)))
                    _attackLocked.Add(target);
        }

        public void OnLeaveMonsterZone(ClientCard card)
        {
            _attackLocked.Remove(card);
            _crowned.Remove(card);
        }

        public void OnActionCommitted(LegalAction action)
        {
            if (!Active || action.Card == null) return;
            var c = action.Card;
            if (action.Type == ExecutorType.SpellSet) _set.Add(c);
            if (action.Type == ExecutorType.SpSummon && c.IsCode(Kagari, Zero, Shizuku, Hayate, Zeke, Typhon, Azalea, Camellia))
                _procedure = c.Id;
            if (action.Type != ExecutorType.Activate) return;
            if (c.Id == Vision && c.Location != CardLocation.Grave) _visionUsed = true;
            if (c.Id == Zero) _zeroUsed = true;
            if (c.Id == Zeke && action.Description == Zeke * 16 + 1) _zekeBoost = true;
            if (c.Id == Lemnisgate) _recycled = 0;
            if (c.Id == Raye && c.Location == CardLocation.MonsterZone) _tagUsed = true;
        }

        private static ActionEvaluation Score(double value, string feature, string why)
        {
            return new ActionEvaluation(value, new Dictionary<string, double> { { feature, 1 } }, why);
        }

        private static bool Target(ClientCard c)
        {
            return c != null && c.Controller == 1 && c.IsFaceup() && !c.IsShouldNotBeTarget()
                && !c.IsShouldNotBeSpellTrapTarget();
        }

        private bool Pilot(int id)
        {
            return Bot.HasInDeck(id) || Bot.HasInGraveyard(id);
        }

        private bool CanSplit
        {
            get { return !_zeroUsed && Pilot(Raye) && Pilot(Roze); }
        }

        private bool Spent(ClientCard card)
        {
            return Battle && card.Attacked;
        }

        private bool Fuel(ClientCard c)
        {
            return c.IsSpell() && (c.Id != Linkage || Bot.Hand.Count(h => h.Id == Linkage) > 1)
                && !c.IsCode(Engage, Rota);
        }

        private bool SpareForZeke(ClientCard c)
        {
            return c.IsFacedown() && (c.IsCode(Lemnisgate, Shark, Vision, Crown) ||
                c.Id == Linkage && Bot.HasInHand(Linkage));
        }

        private bool FieldFuel
        {
            get { return Bot.GetSpells().Any(c => c.IsFacedown() && (c.Id != Linkage || _set.Contains(c))); }
        }

        public bool PreferDirect(ClientCard attacker, IList<ClientCard> defenders)
        {
            if (!Active || attacker.Id != Hayate || !attacker.CanDirectAttack || attacker.IsDisabled())
                return false;
            return attacker.GetAttackPower() >= Enemy.LifePoints ||
                !defenders.Any(m => m.IsFaceup() && !_crowned.Contains(m) && attacker.GetAttackPower() > m.GetDefensePower());
        }

        private static bool ProblemSpell(ClientCard c)
        {
            return c.IsFaceup() && !c.IsDisabled() && c.IsCode(SkullInvitation, EternalSoul, Swords, XyzVeil, DarkSanctuary, DestinyBoard, SpiritShield);
        }

        private static bool Disruptor(ClientCard c)
        {
            return c.IsFaceup() && !c.IsDisabled() &&
                c.IsCode(AssaultStardust, Laggia, CrystalWing, ClearWing, Zero, Bagooska, Lightning, Sphreez, Savage, Avramax);
        }

        private static bool ReplacesItself(ClientCard c)
        {
            return c.IsFaceup() && c.IsCode(GustoGulldo, GustoEgul, Winda);
        }

        private static bool StopsAttack(ClientCard c)
        {
            return c.IsFaceup() && !c.IsDisabled() && c.IsCode(Swords, DarkSanctuary, SpiritShield);
        }

        private bool Blocked
        {
            get { return Enemy.GetMonsterCount() > 0 && !ReadyToHit; }
        }

        private bool BreakWithZero
        {
            get
            {
                // Zero cannot be Link material. Keep its shared effect when an
                // attack cannot clear the way or a set monster can absorb it.
                return (Battle || Main && _duel.Turn > 1 && _duel.MainPhase.CanBattlePhase)
                    && CanSplit && Enemy.GetMonsterCount() > 0 && (Blocked || LiveLinkage ||
                        Enemy.GetMonsters().Any(m => m.IsFacedown() || m.IsDefense()));
            }
        }

        private static bool CanAnchor(ClientCard m)
        {
            return Target(m) && m.HasType(CardType.Effect) && !m.IsDisabled();
        }

        private bool CanSteal
        {
            get
            {
                return Open && Bot.GetGraveyardSpells().Count >= 3 && Enemy.GetMonsters().Any(CanAnchor);
            }
        }

        private bool PreserveLinkage
        {
            get
            {
                // Keeping the main zones empty matters when the borrowed body
                // would strand a live battle line with no second material.
                return LiveLinkage && !Bot.HasInHand(Raye) && !Bot.HasInHand(Roze) &&
                    (Bot.GetMonsterCount() > 0 || FieldFuel || Bot.Hand.Any(h => h.Id != Anchor && Fuel(h)));
            }
        }

        private bool StealForLethal
        {
            get
            {
                return Main && _duel.Turn > 1 && _duel.MainPhase.CanBattlePhase && Open &&
                    Enemy.GetMonsterCount() == 1 && Bot.GetGraveyardSpells().Count >= 3 &&
                    Enemy.GetMonsters().Any(m => Target(m) && !m.IsDisabled() && m.HasType(CardType.Effect) &&
                        m.IsAttack() && m.Attack >= Enemy.LifePoints);
            }
        }

        private bool ReadyToHit
        {
            get
            {
                if (Enemy.GetSpells().Any(m => StopsAttack(m) && m.Id == Swords)) return false;
                return Bot.GetMonsters().Any(c => !_attackLocked.Contains(c) && c.IsFaceup() && c.IsAttack() && c.Attack > 0 &&
                    (!Enemy.GetMonsters().Any() || c.Id == Hayate && !c.IsDisabled() ||
                    !Enemy.GetMonsters().Any(m => m.IsFaceup() && m.Id == Avramax && !m.IsDisabled()) &&
                    Enemy.GetMonsters().Any(m => m.IsFaceup() && c.Attack > m.GetDefensePower())));
            }
        }

        public bool TryEvaluate(LegalAction action, out ActionEvaluation evaluation, out string reason)
        {
            evaluation = null;
            reason = "Keep the Sky Striker battle route and its remaining resources.";
            if (!Active) return false;
            var c = action.Card;
            bool attackTurn = Main && _duel.Turn > 1 && _duel.MainPhase.CanBattlePhase;
            bool empty = Bot.GetMonsterCount() == 0;
            if (action.Type == ExecutorType.GoToBattlePhase)
            {
                if (ReadyToHit || empty && LiveLinkage && FieldFuel)
                    evaluation = Score(70, "pressure", "Enter battle before converting an unused attacker or committed Linkage fuel.");
                else return false;
            }
            else if (c == null) return false;
            else if (action.Type == ExecutorType.Activate)
            {
                if (!Effect(action, out evaluation)) return false;
            }
            else if (action.Type == ExecutorType.Summon && c.IsCode(Raye, Roze))
            {
                bool stolen = Bot.GetMonsters().Any(m => !m.HasSetcode(0x1115) && m.IsDisabled());
                if (attackTurn && stolen && !Bot.HasInMonstersZone(Raye))
                    evaluation = Score(c.Id == Raye ? 77 : 75, "pressure", "Add a pilot alongside the borrowed monster.");
                else if (Own && (empty || Open && Blocked && Bot.HasInExtra(Zeke) &&
                    Enemy.GetMonsters().Any(Banishable) && !Bot.HasInMonstersZone(Zero)) &&
                    !(Main && !attackTurn && (Bot.HasInHand(Engage) || Bot.HasInHand(Hornet))))
                    evaluation = Score(c.Id == Raye ? 60 : Blocked && !CanSplit && LiveLinkage ? 45 : 23, "develop", "Normal summon a pilot and retain the tag for battle.");
            }
            else if (action.Type == ExecutorType.SpSummon && c.IsCode(Hayate, Kagari, Shizuku, Zeke, Zero, Typhon, Azalea, Camellia))
            {
                if (c.Id == Camellia && attackTurn && !Open && !Bot.HasInMonstersZone(Raye) &&
                    !ReadyToHit && Bot.HasInExtra(Kagari))
                    evaluation = Score(36, "develop", "Convert spare bodies into an Engage recovery.");
                else if (c.Id == Typhon && Blocked && (Bot.HasInMonstersZone(Zero) || Bot.GetMonsterCount() == 1 &&
                    !Bot.HasInMonstersZone(Raye) && !LiveLinkage))
                    evaluation = Score(37, "interaction", "Return a blocker with TY-PHON after normal development stalls.");
                else if (c.Id == Zeke && attackTurn && _tagUsed && LiveLinkage && Bot.HasInMonstersZone(Raye) &&
                    Bot.HasInMonstersZone(Roze) && Enemy.GetMonsterCount() == 0 && Bot.HasInExtra(Kagari))
                    evaluation = Score(72, "pressure", "Free both main zones to make Linkage live after the split.");
                else if (c.Id == Azalea && Enemy.GetSpells().Any(ProblemSpell) && !ReadyToHit)
                    evaluation = Score(46, "interaction", "Clear a persistent opposing spell or trap with Azalea.");
                else if (c.Id == Camellia && Own && _duel.Phase == DuelPhase.Main2 &&
                    Bot.GetMonsters().Any(m => !m.HasSetcode(0x1115) && m.IsDisabled()))
                    evaluation = Score(41, "recovery", "Convert borrowed material before it returns to the opponent.");
                else if (c.Id == Zeke && Enemy.GetMonsters().Any(m => ReplacesItself(m) && Banishable(m)))
                    evaluation = Score(75, "interaction", "Banish a recruiter before battle can trigger another summon.");
                else if (c.Id == Zero && attackTurn && CanSplit && Blocked)
                    evaluation = Score(53, "interaction", "Make Zero to release both pilots and remove the blocker.");
                else if (c.Id == Hayate && attackTurn && Enemy.LifePoints <= 1500 && Enemy.GetMonsterCount() > 0 &&
                    !Bot.HasInMonstersZone(Hayate) && !Bot.HasInMonstersZone(Raye))
                    evaluation = Score(76, "pressure", "Use Hayate to finish directly through a blocker.");
                else if (c.Id == Zeke && Bot.GetMonsterCount() >= 2 && Enemy.GetMonsters().Any(Banishable))
                    evaluation = Score(42, "interaction", "Clear a blocker with two available bodies.");
                else if (c.Id == Kagari && Bot.HasInGraveyard(Engage) && !Bot.HasInMonstersZone(Zero))
                    evaluation = Score(38, "recovery", "Recover Engage with Kagari.");
                else if (c.Id == Hayate && Main && !attackTurn && Bot.HasInMonstersZone(Kagari) && LiveLinkage)
                    evaluation = Score(40, "develop", "Use Kagari as the bridge to Hayate for the setup Linkage.");
                else if (c.Id == Hayate && attackTurn && !ReadyToHit && !Bot.HasInMonstersZone(Zeke))
                    evaluation = Score(20, "pressure", "Use the direct attacker against a blocked board.");
                else if (c.Id == Shizuku && !attackTurn && !Bot.HasInMonstersZone(Zero))
                    evaluation = Score(12, "recovery", "Prepare an End Phase search.");
            }
            else if (action.Type == ExecutorType.SpellSet)
            {
                if (attackTurn && Bot.HasInMonstersZone(Zeke) && !_zekeBoost &&
                    !Bot.GetSpells().Any(SpareForZeke) && c.IsCode(Lemnisgate, Shark, Crown))
                    evaluation = Score(71, "pressure", "Commit one spare spell for Zeke's 1000 ATK.");
                else if (attackTurn && empty && LiveLinkage && !FieldFuel && Fuel(c))
                    evaluation = Score(c.Id == Lemnisgate ? 33 : c.Id == Fallen || c.Id == Anchor ? 25 : 28,
                        "develop", "Set one expendable spell to send for Linkage.");
                else if (!attackTurn && c.IsCode(Anchor, Fallen, Linkage, Lemnisgate, Crown, Ultimate, Shark) &&
                    !Bot.HasInSpellZone(c.Id) && Bot.GetSpellCount() < 4)
                    evaluation = Score(5, "protection", "Keep a response for the opposing turn.");
            }
            else if ((action.Type == ExecutorType.MonsterSet || action.Type == ExecutorType.Summon) &&
                c.IsCode(Ash, Belle, MaxxC, Droll, Ogre, Raye, Roze))
            {
                if (action.Type == ExecutorType.Summon && attackTurn && !Open && !ReadyToHit &&
                    Bot.HasInExtra(Camellia) && Bot.HasInExtra(Kagari) && !Bot.HasInMonstersZone(Zero))
                {
                    evaluation = Score(10, "develop", "Use a spare effect monster with the borrowed body for Camellia.");
                    reason = evaluation.Reason;
                    return true;
                }
                reason = "Keep hand traps in hand and the main zones free for spells.";
                return true;
            }
            else return false;
            if (evaluation != null) reason = evaluation.Reason;
            return true;
        }

        private static bool Banishable(ClientCard c)
        {
            return c.Controller == 1 && c.IsFaceup() && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget();
        }

        private int BounceCount()
        {
            int pairs = Math.Min(Bot.Graveyard.Count(m => m.IsMonster() && m.HasSetcode(0x1115)),
                Bot.Graveyard.Count(m => m.IsSpell() && m.HasSetcode(0x115)));
            return Math.Min(Math.Min(pairs * 2 / 3, 2), Enemy.GetMonsterCount() + Enemy.GetSpellCount());
        }

        private bool Effect(LegalAction action, out ActionEvaluation result)
        {
            result = null;
            var c = action.Card;
            bool empty = Bot.GetMonsterCount() == 0;
            bool setup = Main && (_duel.Turn == 1 || !_duel.MainPhase.CanBattlePhase);
            bool pilot = Bot.HasInHand(Raye) || Bot.HasInMonstersZone(Raye);
            bool spell = c.Location == CardLocation.Hand || c.Location == CardLocation.SpellZone;
            var chain = _duel.CurrentChainInfo.LastOrDefault();
            bool hostile = chain != null && chain.ActivatePlayer == 1;
            bool fieldEffect = hostile && chain.ActivateLocation == CardLocation.MonsterZone &&
                Enemy.GetMonsters().Contains(chain.RelatedCard) && !chain.RelatedCard.IsDisabled();
            switch (c.Id)
            {
                case Belle:
                case Ogre:
                case Ash:
                case Droll:
                    if (c.Id == Ash && hostile && chain.IsActivateCode(Upstart)) break;
                    if (c.Id == Droll ? !_locked && !Own && Quiet : hostile)
                        result = Score(54, "interaction", "Interrupt a server-confirmed opposing deck effect.");
                    break;
                case Mst:
                    if (!spell || !Quiet || !Enemy.GetSpells().Any(ProblemSpell)) return false;
                    result = Score(92, "interaction", "Remove the visible spell or trap that stops the battle line.");
                    break;
                case Typhon:
                    if (c.Location == CardLocation.MonsterZone && Enemy.GetMonsterCount() > 0)
                        result = Score(80, "interaction", "Return the largest opposing blocker without targeting.");
                    break;
                case Camellia:
                    if (c.Location == CardLocation.Grave && Enemy.GetMonsterCount() > 0 ||
                        c.Location == CardLocation.MonsterZone && Bot.HasInDeck(Engage))
                        result = Score(40, "recovery", "Send a blocker or prepare Engage for recovery.");
                    break;
                case Azalea:
                    if (action.Description == Azalea * 16 + 1 && Enemy.BattlingMonster != null ||
                        _duel.LastSummonedCards.Contains(c) && (Enemy.GetMonsters().Any() || Enemy.GetSpells().Any()))
                        result = Score(48, "interaction", "Use the offered destruction during summon or combat.");
                    break;
                case MaxxC:
                    var last = _duel.GetCurrentChainCard();
                    if (!Own && !_locked && (_duel.LastChainPlayer == 1 && last != null &&
                        last.IsCode(Hornet, Linkage, Raye, Roze, 50486289, 43722862, GustoGulldo, GustoEgul, Winda) || Quiet && Enemy.GetMonsterCount() >= 2))
                        result = Score(45, "advantage", "Wait for public summon pressure before using Maxx C.");
                    break;
                case Ultimate:
                    if (spell && hostile && (chain.ActivateType & (int)CardType.Monster) != 0 &&
                        (chain.ActivateLocation == CardLocation.Hand || chain.ActivateLocation == CardLocation.Grave))
                        result = Score(88, "interaction", "Answer the opposing hand or graveyard effect without paying LP.");
                    else if (spell && Bot.LifePoints > 800 && (fieldEffect && Target(chain.RelatedCard) ||
                        Quiet && Main && Enemy.GetMonsters().Any(m => Target(m) && !m.IsDisabled() && (m.Id == Amatsu || Disruptor(m)))))
                        result = Score(74, "interaction", "Disable one public field threat while retaining enough LP.");
                    break;
                case Crown:
                    if (spell && (fieldEffect && chain.RelatedCard.IsFaceup() ||
                        Quiet && Main && Enemy.GetMonsters().Any(m => m.IsFaceup() && !m.IsDisabled() && m.IsCode(Zero, AssaultStardust, CrystalWing, Savage, Avramax)) ||
                        !Own && Quiet && Enemy.BattlingMonster != null && Enemy.BattlingMonster.IsAttack() &&
                        !Enemy.BattlingMonster.IsDisabled() && Enemy.BattlingMonster.Attack >= Bot.LifePoints))
                        result = Score(72, "interaction", "Stop a field effect or lethal attacker without needing a target.");
                    break;
                case Shark:
                    if (spell && Main && Quiet && Open && empty && !pilot && !LiveLinkage &&
                        !Bot.HasInHand(Roze) && Bot.GetGraveyardSpells().Count >= 3 &&
                        Bot.Hand.Any(h => h.IsMonster()) && Enemy.Graveyard.Any(m => m.HasType(CardType.Effect)))
                        result = Score(22, "develop", "Borrow a graveyard body to make a Link Summon.");
                    else if (spell && Open && (hostile && chain.ActivateLocation == CardLocation.Grave &&
                        Enemy.Graveyard.Contains(chain.RelatedCard) && chain.RelatedCard.IsCode(Raye, Roze, AssaultStardust)
                        || Quiet && Enemy.Graveyard.Any(m => m.Id == AssaultStardust)))
                        result = Score(64, "interaction", "Remove a pilot before its graveyard revival resolves.");
                    break;
                case Albion:
                    if (c.Location == CardLocation.Grave && _duel.Phase == DuelPhase.End && Bot.HasInDeck(Fallen))
                        result = Score(42, "recovery", "Recover the remaining Fallen in the End Phase.");
                    break;
                case Roze:
                    if (c.Location == CardLocation.Grave || c.Location == CardLocation.Hand &&
                        (Battle && Quiet && !LiveLinkage && _summoned.Contains(Kagari) &&
                        !Bot.HasInGraveyard(Linkage) && !Bot.HasInMonstersZone(Zero) ||
                        Main && !ReadyToHit && Bot.HasInMonstersZone(Raye) && Bot.HasInExtra(Zeke) &&
                        Enemy.GetMonsterCount() > 1))
                        result = Score(35, "develop", "Extend with Roze when the main zone is no longer needed.");
                    break;
                case Kaina:
                    if (!Own && Enemy.GetMonsters().Any(Banishable))
                        result = Score(40, "protection", "Stop an opposing attacker with Kaina.");
                    break;
                case Amatsu:
                    if (hostile && action.Description == Amatsu * 16 ||
                        !Own && Enemy.BattlingMonster != null && action.Description == Amatsu * 16 + 1)
                        result = Score(55, "interaction", "Use the offered redirection or defensive battle removal.");
                    break;
                case Lemnisgate:
                    if (c.Location == CardLocation.Grave)
                    {
                        if (!Own && Quiet && Bot.HasInMonstersZone(Raye) && Bot.HasInMonstersZone(Roze) &&
                            Bot.HasInExtra(Zeke) && !_summoned.Contains(Zeke) && Enemy.GetMonsters().Any(Banishable))
                            result = Score(40, "interaction", "Link the two pilots into Zeke for a live banish.");
                    }
                    // A set can simply be set again while Main Phase is open.
                    else if (spell && Quiet && BounceCount() > 0 &&
                        (!Own && (Enemy.GetMonsterCount() > 0 || _duel.Phase == DuelPhase.End) ||
                        Main && Enemy.GetMonsterCount() > 0 && !ReadyToHit))
                        result = Score(43, "interaction", "Recycle balanced pairs to return opposing cards.");
                    break;
                case Raye:
                    if (c.Location == CardLocation.Grave)
                        result = Score(52, "recovery", "Revive Raye after losing the Link.");
                    else if (!_tagUsed && c.Location == CardLocation.MonsterZone &&
                        (Quiet && (Spent(c) || setup || Main && !ReadyToHit && !Bot.HasInHand(Fallen) ||
                        !Own && _duel.Phase == DuelPhase.BattleStart && Enemy.GetMonsterCount() > 0)
                        || hostile && (_duel.ChainTargets.Contains(c) || chain.IsActivateCode(92501449))))
                        result = Score(63, "pressure", "Tag Raye after attacking or to evade a targeted response.");
                    break;
                case Zero:
                    bool split = action.Description == Zero * 16 + 1;
                    if (_zeroUsed) break;
                    if (split)
                    {
                        // Raye has already tagged on the Raye opener. Keep the
                        // Linkage chain instead of stranding two pilots in main zones.
                        if (_tagUsed && Battle && LiveLinkage && !_summoned.Contains(Kagari)) break;
                        if (CanSplit && (Quiet && (Spent(c) || BreakWithZero && Blocked) || !Own && (Quiet || _duel.LastChainPlayer == 1) &&
                            Enemy.GetMonsters().Any(m => m.IsFaceup())))
                            result = Score(67, "pressure", "Release Zero for both pilots after combat or in response.");
                    }
                    else if ((action.Description == Zero * 16 || action.Description == -1 || action.Description == 0)
                        && !_locked && !BreakWithZero && !(Battle && CanSplit && (_summoned.Contains(Kagari) || LiveLinkage)))
                        result = Score(62, "advantage", "Use Zero's shared effect for access to the next spell.");
                    break;
                case Kagari:
                    if (Bot.GetGraveyardSpells().Any())
                        result = Score(64, "recovery", "Recover the spent spell from the offered graveyard targets.");
                    break;
                case Hayate:
                    if (Battle && !Enemy.GetMonsters().Any(m => m.IsFaceup() && !m.IsDisabled() && m.Id == CrystalWing))
                        result = Score(24, "recovery", "Prepare Kagari recovery after combat.");
                    break;
                case Shizuku:
                    if (!_locked && _duel.Phase == DuelPhase.End)
                        result = Score(30, "advantage", "Take the available End Phase search.");
                    break;
                case Zeke:
                    if (Main && action.Description == Zeke * 16 + 1 && Bot.GetSpells().Any(SpareForZeke))
                        result = Score(74, "pressure", "Send spare back row for Zeke's combat boost.");
                    else if ((action.Description == Zeke * 16 || (action.Description == -1 || action.Description == 0)
                        && _duel.LastSummonedCards.Contains(c)) && Enemy.GetMonsters().Any(Banishable))
                        result = Score(40, "interaction", "Use the Link Summon banish on a public opposing monster.");
                    break;
                case Linkage:
                    if (!spell || !Open) break;
                    if (hostile && Bot.GetMonsters().Any(m => m.Sequence >= 5 && _duel.ChainTargets.Contains(m)))
                        result = Score(60, "protection", "Send the targeted Link before the opponent removes it.");
                    if (!Quiet) break;
                    if (Battle && (empty && FieldFuel || Bot.GetMonsters().Any(m => m.Sequence >= 5 &&
                        (Spent(m) || Blocked && m.Id != Hayate && (CanSplit && !_summoned.Contains(Zero)
                            || !_summoned.Contains(Hayate) && Bot.HasInExtra(Hayate))))))
                        result = Score(61, "pressure", "Exchange spent material for a fresh battle attacker.");
                    else if (setup && Bot.HasInMonstersZone(Hayate))
                        result = Score(44, "develop", "Convert the setup Link to Zero.");
                    break;
                case Fallen:
                    if (spell && (Bot.HasInExtra(Albion) || Bot.HasInExtra(Ecclesia)) &&
                        (Enemy.GetMonsters().Any(m => Target(m) && !_crowned.Contains(m)) ||
                        Enemy.GetSpells().Any(m => Target(m) && ProblemSpell(m))) && (Main && Quiet || !Own && Quiet ||
                        _duel.LastChainPlayer == 1 && _duel.ChainTargets.Contains(c)))
                        result = Score(85, "interaction", "Destroy a visible blocker before committing the pilot.");
                    break;
                case Anchor:
                    if (spell && Quiet && StealForLethal)
                        result = Score(90, "pressure", "Take the only blocker with three spells in grave for a lethal attack.");
                    else if (spell && Main && Open && Quiet &&
                        Enemy.GetMonsters().Any(m => CanAnchor(m) && Disruptor(m) &&
                            (m.Id == AssaultStardust || m.Id == Laggia || m.Id == Bagooska)))
                        result = Score(76, "interaction", "Force an opposing negate before committing the starter.");
                    else if (spell && Quiet && CanSteal && (Main && Blocked && !PreserveLinkage || !Own &&
                        (Enemy.BattlingMonster != null || _duel.Phase == DuelPhase.BattleStart)))
                        result = Score(73, "interaction", "Move an opposing blocker to our side before combat.");
                    else if (spell && Open && _duel.LastChainPlayer == 1 &&
                        Enemy.GetMonsters().Any(m => Target(m) && !m.IsDisabled() && _duel.GetCurrentChainCard() == m))
                        result = Score(80, "interaction", "Negate the face-up opposing chain source.");
                    break;
                case Rota:
                case Engage:
                    if (!_locked && Quiet && Own && _duel.Phase == DuelPhase.Main2 && c.Id == Engage && Open && spell)
                        result = Score(44, "recovery", "Convert the recovered search into interaction before setting.");
                    else if (!_locked && Quiet && Main && spell && (c.Id == Engage && Open || c.Id == Rota && !pilot))
                        result = Score(c.Id == Rota && Blocked && LiveLinkage ? 78 :
                            c.Id == Engage && !setup && !LiveLinkage && !empty ? 72 :
                            c.Id == Engage && Blocked ? 69 : pilot && !setup ? 14 : 56, "advantage", "Search a missing starter or follow-up.");
                    break;
                case Hornet:
                    if (Quiet && Main && empty && (setup || !pilot && !LiveLinkage))
                        result = Score(31, "develop", "Make the token for a Link Summon.");
                    break;
                case Vision:
                case Desires:
                case Upstart:
                    if (!Main || !Quiet || _locked || !spell) break;
                    // The first Vision can fetch MST without paying a discard.
                    // On later uses the host may offer only the draw option.
                    if (c.Id == Vision && !_visionUsed && Bot.HasInDeck(Mst) && Enemy.GetSpells().Any(ProblemSpell))
                    {
                        result = Score(91, "interaction", "Find Mystical Space Typhoon for a public attack lock.");
                        break;
                    }
                    if (ReadyToHit) break;
                    bool blocked = Enemy.GetMonsterCount() > 0;
                    if (!blocked && (pilot || !empty || LiveLinkage && (FieldFuel || Bot.Hand.Any(Fuel)))) break;
                    if (blocked && c.Id == Upstart && (Bot.HasInMonstersZone(Zeke) ||
                        Bot.HasInMonstersZone(Raye) && Bot.HasInMonstersZone(Roze))) break;
                    if (blocked && Enemy.GetMonsterCount() == 1 && CanSplit && pilot &&
                        c.IsCode(Upstart, Desires) && !Enemy.GetMonsters().Any(Disruptor)) break;
                    if (blocked && c.Id == Upstart && Enemy.GetMonsterCount() == 1 &&
                        (pilot || LiveLinkage && (FieldFuel || Bot.Hand.Any(Fuel))) &&
                        Enemy.GetMonsters().Any(m => m.IsFacedown() || m.GetDefensePower() < 1500)) break;
                    if (c.Id == Vision && (action.Description == Vision * 16 + 1 ||
                        _visionUsed && !Enemy.GetSpells().Any() ||
                        !Bot.Hand.Any(h => h != c && h.HasType(CardType.QuickPlay) && Fuel(h) &&
                            !h.IsCode(Fallen, Hornet))))
                        break;
                    if (c.Id == Desires && Bot.Deck.Count < 12) break;
                    result = Score((blocked ? 16 : 0) + (c.Id == Vision ? 51 : c.Id == Upstart ? 50 : 48),
                        "advantage", "Draw while blocked, then reassess the actual hand and board.");
                    break;
                default:
                    return false;
            }
            return true;
        }

        private int[] Search(int id)
        {
            if (id == Rota) return new[] { Raye, Roze };
            if (id == Engage && Own && _duel.Phase == DuelPhase.Main2)
                return Bot.HasInHand(Anchor) || Bot.HasInSpellZone(Anchor)
                    ? new[] { Lemnisgate, Linkage, Raye } : new[] { Anchor, Lemnisgate, Linkage };
            if (id == Shizuku) return new[] { Engage, Anchor, Linkage };
            if (Main && id == Engage && _duel.Turn > 1 && !Bot.HasInHand(Raye) && Bot.GetMonsterCount() == 0)
                return new[] { Raye, Hornet, Linkage, Anchor };
            if (Main && id == Engage && LiveLinkage && Bot.HasInHand(Anchor))
                return new[] { Hornet, Lemnisgate, Raye };
            if (Main && id == Engage && LiveLinkage && Bot.HasInHand(Raye))
                return new[] { Anchor, Hornet, Lemnisgate };
            if (Main && _duel.Turn > 1 && Blocked && Enemy.GetMonsters().Any(CanAnchor) &&
                !Bot.HasInHand(Anchor) && Bot.GetGraveyardSpells().Count >= (id == Engage ? 2 : 3))
                return new[] { Anchor, Engage, Linkage, Raye };
            if (Battle || Main && _duel.Turn > 1 && Bot.GetMonsterCount() > 0)
                return new[] { Linkage, Engage, Anchor, Hornet };
            if (id == Kagari) return new[] { Engage, Linkage, Anchor, Hornet };
            if (id == Zero) return new[] { Engage, Anchor, Linkage };
            if (Bot.HasInMonstersZone(Zero)) return new[] { Lemnisgate, Anchor, Linkage };
            if (_duel.Turn == 1 && !_summoned.Contains(Kagari) && !Bot.HasInHand(Hornet))
                return new[] { Hornet, Linkage, Anchor };
            return Bot.HasInHand(Raye) || Bot.GetMonsterCount() > 0
                ? new[] { Linkage, Anchor, Hornet } : new[] { Raye, Hornet, Linkage, Anchor };
        }

        private static IEnumerable<ClientCard> Prefer(IList<ClientCard> cards, params int[] ids)
        {
            return cards.OrderBy(c => Array.IndexOf(ids, c.Id) < 0 ? ids.Length : Array.IndexOf(ids, c.Id));
        }

        public IList<ClientCard> SelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (!Active || cards.Count == 0 || max < 1 || cards.Any(c => c == null)) return null;
            var resolution = _duel.GetCurrentSolvingChainInfo();
            var source = resolution ?? (_duel.GetCurrentChainCard() == null ? null : _duel.CurrentChainInfo.LastOrDefault());
            int id = source != null && source.ActivatePlayer == 0 ? source.ActivateId : 0;
            IEnumerable<ClientCard> ordered = null;
            if (id == Mst && hint == HintMsg.Destroy)
                ordered = cards.Where(m => m.Controller == 1).OrderByDescending(StopsAttack).ThenByDescending(ProblemSpell)
                    .ThenByDescending(m => m.IsFaceup() && m.HasType(CardType.Continuous));
            else if (id == Typhon && resolution != null && hint == HintMsg.ReturnToHand)
                ordered = cards.Where(m => m.Controller == 1).OrderByDescending(m => m.IsFaceup() ? m.GetDefensePower() : 0);
            else if (id == Camellia && hint == HintMsg.ToGrave)
                ordered = resolution != null ? Prefer(cards, Engage, Linkage, Raye)
                    : cards.Where(m => m.Controller == 1).OrderByDescending(m => m.IsFaceup() ? m.GetDefensePower() : 0);
            else if (id == Azalea && hint == HintMsg.Destroy)
                ordered = cards.Where(m => m.Controller == 1).OrderByDescending(StopsAttack).ThenByDescending(ProblemSpell)
                    .ThenByDescending(m => m.IsFaceup() ? m.GetDefensePower() : 0);
            else if (id == Azalea && hint == HintMsg.Remove)
                ordered = cards.OrderBy(m => m.IsCode(Linkage, Engage));
            else if (id == Crown && resolution != null && hint == HintMsg.Faceup)
            {
                var previous = _duel.CurrentChainInfo.Take(_duel.SolvingChainIndex - 1).LastOrDefault();
                ordered = cards.OrderByDescending(m => m.Controller == 1)
                    .ThenByDescending(m => previous != null && previous.RelatedCard == m)
                    .ThenByDescending(m => m == Enemy.BattlingMonster)
                    .ThenByDescending(Disruptor).ThenByDescending(m => m.Attack);
            }
            else if (id == Albion && hint == HintMsg.OperateCard)
                ordered = Prefer(cards, Fallen);
            else if (id == Shark && hint == HintMsg.Remove)
                ordered = cards.Where(m => m.Controller == 1).OrderByDescending(m => _duel.CurrentChain.Contains(m))
                    .ThenByDescending(m => m.Id == AssaultStardust).ThenByDescending(m => m.HasType(CardType.Effect))
                    .ThenByDescending(m => m.Attack);
            else if (id == Amatsu && hint == HintMsg.Destroy)
                ordered = cards.OrderByDescending(m => m.Controller == 1)
                    .ThenByDescending(m => m == Enemy.BattlingMonster).ThenByDescending(m => m.Id == Amatsu);
            else if (id == Kaina && hint == HintMsg.Faceup)
                ordered = cards.Where(m => m.Controller == 1).OrderByDescending(m => m.Attack);
            else if (id == Lemnisgate && hint == HintMsg.ToDeck && resolution == null)
            {
                // SelectSameCount asks for a single card per click. Finish only
                // on a balanced prompt, at four or six cards for one or two returns.
                if (min == 0 && cancelable && _recycled >= (BounceCount() >= 2 ? 6 : 4))
                    return new List<ClientCard>();
                ordered = cards.OrderByDescending(m => m.IsSpell() == (_recycled % 2 == 0))
                    .ThenBy(m => m.IsCode(Raye, Roze));
                _recycled++;
            }
            else if (id == Lemnisgate && resolution != null && hint == HintMsg.ReturnToHand)
            {
                var returns = cards.Where(m => m.Controller == 1).OrderByDescending(m => m.IsMonster())
                    .ThenByDescending(m => m.GetDefensePower()).Take(max).ToList();
                if (returns.Count >= min) return returns;
                return cancelable ? new List<ClientCard>() : null;
            }
            else if (id == Lemnisgate && resolution != null && hint == HintMsg.SpSummon)
                ordered = Prefer(cards, Zeke);
            else if (hint == HintMsg.LinkMaterial && (_procedure != 0 && source == null || id == Lemnisgate))
                ordered = Prefer(cards, Token, Roze, Hayate, Kagari, Shizuku, Raye);
            else if (hint == HintMsg.AddToHand && (id == Kagari && resolution == null ||
                resolution != null && (id == Zero || id == Engage || id == Rota || id == Shizuku)))
                ordered = Prefer(cards, Search(id));
            else if (resolution != null && id == Raye && hint == HintMsg.SpSummon)
                ordered = !Own ? Prefer(cards, Amatsu, Kaina, Zero, Shizuku)
                    : _summoned.Contains(Zero) ? Prefer(cards, Hayate, Shizuku, Kagari)
                    : Prefer(cards, Zero, Hayate, Kagari, Shizuku);
            else if (resolution != null && id == Linkage && hint == HintMsg.ToGrave)
                ordered = cards.OrderByDescending(c => c.Location == CardLocation.MonsterZone && c.Sequence >= 5)
                    .ThenByDescending(c => c.Id == Lemnisgate).ThenByDescending(c => _set.Contains(c));
            else if (resolution != null && id == Linkage && hint == HintMsg.SpSummon)
                ordered = !Battle ? Prefer(cards, Zero, Shizuku)
                    : Enemy.GetMonsters().Any(m => m.IsFacedown() || m.GetDefensePower() >= 1500) &&
                        (CanSplit && !_summoned.Contains(Zero) || !_summoned.Contains(Hayate))
                        ? (CanSplit && !_summoned.Contains(Zero) ? Prefer(cards, Zero, Hayate, Kagari) : Prefer(cards, Hayate, Kagari))
                    : !_summoned.Contains(Kagari)
                    ? Prefer(cards, Kagari, Zero, Hayate) : Prefer(cards, Zero, Hayate, Shizuku);
            else if (resolution != null && id == Zero && hint == HintMsg.Destroy)
                ordered = cards.Where(c => c.Controller == 1).OrderByDescending(StopsAttack).ThenBy(m => _crowned.Contains(m))
                    .ThenByDescending(c => c.Location == CardLocation.MonsterZone)
                    .ThenByDescending(ProblemSpell)
                    .ThenByDescending(c => c.IsFaceup() && c.Id != CrystalWing)
                    .ThenByDescending(c => c.IsFaceup() ? c.GetDefensePower() : 0);
            else if (resolution != null && id == Zero && cards.All(c => c.IsCode(Raye, Roze)))
                ordered = cards.OrderByDescending(c => c.Location == CardLocation.Grave);
            else if (resolution != null && id == Hayate && hint == HintMsg.ToGrave)
                ordered = Prefer(cards, Engage, Linkage, Raye);
            else if (resolution != null && id == Vision && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Hand))
                ordered = Prefer(cards, Lemnisgate, Shark, Vision, Crown, Ultimate, Anchor, Hornet);
            else if (id == Fallen && hint == HintMsg.ToGrave)
                ordered = Prefer(cards, Albion, Ecclesia);
            else if (id == Fallen && hint == HintMsg.Destroy)
                ordered = cards.Where(m => Target(m) && !_crowned.Contains(m)).OrderByDescending(StopsAttack).ThenByDescending(ProblemSpell)
                    .ThenByDescending(c => c.IsMonster()).ThenByDescending(c => c.GetDefensePower());
            else if ((id == Anchor || id == Ultimate || id == Roze) && hint == HintMsg.Disable)
                ordered = cards.Where(Target).OrderByDescending(c => _duel.CurrentChain.Contains(c))
                    .ThenByDescending(Disruptor).ThenByDescending(c => c.Attack);
            else if (id == Zeke && hint == HintMsg.ToGrave)
                ordered = cards.Where(SpareForZeke).OrderByDescending(m => m.Id == Lemnisgate);
            else if (id == Zeke && hint == HintMsg.Remove)
                ordered = cards.Where(Banishable).OrderByDescending(c => c.GetDefensePower());
            if (ordered == null) return null;
            var chosen = ordered.Take(Math.Min(max, Math.Max(min, 1))).ToList();
            if (id == Crown && resolution != null && hint == HintMsg.Faceup && chosen.Count == 1)
                _crowned.Add(chosen[0]);
            if (chosen.Count >= min) return chosen;
            return cancelable ? new List<ClientCard>() : null;
        }

        public int SelectOption(IList<int> options)
        {
            if (!Active) return -1;
            int counter = options.IndexOf(Ultimate * 16 + 2);
            if (counter >= 0) return counter;
            var source = _duel.GetCurrentSolvingChainInfo();
            if (source != null && source.ActivatePlayer == 0 && source.IsActivateCode(Albion) &&
                Own && options.Contains(1153)) return options.IndexOf(1153);
            int removal = options.IndexOf(Vision * 16 + 3);
            if (removal >= 0 && Enemy.GetSpells().Any(ProblemSpell)) return removal;
            int draw = options.IndexOf(Vision * 16 + 2);
            return draw >= 0 ? draw : options.IndexOf(Fallen * 16 + 1);
        }

        public bool? SelectYesNo(int description)
        {
            if (!Active) return null;
            var source = _duel.GetCurrentSolvingChainInfo();
            if (source == null || source.ActivatePlayer != 0) return null;
            if (source.IsActivateCode(Shark) && description == Shark * 16)
                return Main && !Bot.HasInHand(Raye) && !LiveLinkage && Bot.Hand.Any(h => h.IsMonster());
            if (source.IsActivateCode(Roze) && description == Roze * 16 + 2)
                return Enemy.GetMonsters().Any(m => m.IsFaceup() && !m.IsDisabled());
            if (source.IsActivateCode(Anchor) && description == Anchor * 16)
                return !Own || Blocked && !PreserveLinkage ||
                    source.Targets.Any(m => m != null && m.IsAttack() && m.Attack >= Enemy.LifePoints)
                    || !LiveLinkage && !Bot.HasInHand(Raye);
            if (source.IsActivateCode(Lemnisgate) && description == Lemnisgate * 16 + 1)
                return Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0;
            if (source.IsActivateCode(Zero) && description == Zero * 16 + 2)
                return Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0;
            if (source.IsActivateCode(Engage) && description == Engage * 16)
                return !_locked && Bot.Deck.Count > 1;
            return null;
        }
    }
}
