using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Vampire", "AI_Vampire")]
    public sealed class VampireExecutor : RouteExecutor
    {
        private const int Ghost = 90299015, Familiar = 34250214, Retainer = 70645913;
        private const int Grace = 40607210, Shadow = 14212201, Scarlet = 79523365;
        private const int Voivode = 4918855, Fraulein = 6039967;
        private const int Domain = 5795882, Desire = 69700783, Domination = 68688135;
        private const int World = 4064256, Banshee = 66570171, Doomking = 39185163;
        private const int UniZombie = 49959355, Bloom = 92964816, Mezuki = 92826944;
        private const int Burial = 81439173, OneForOne = 2295440;
        private const int Linkuriboh = 41999284, Sucker = 37129797, YukiOnna = 2645637;
        private const int Beatrice = 27552504, Sheridan = 32302078, ZombieVampire = 73082255;

        private bool _familiarRevived;
        private bool _retainerRevived;
        private bool _ghostSummonUsed;
        private bool _usedNegate;
        private bool _usedBanish;

        public VampireExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Voivode, VoivodeEffect);
            AddExecutor(ExecutorType.Activate, Doomking, DoomkingEffect);
            AddExecutor(ExecutorType.Activate, Domination, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, YukiOnna, () => Ready()
                && Enemy.GetFaceupMonsters().Any(c => c.Attack > 0));
            AddExecutor(ExecutorType.Activate, Fraulein, FrauleinEffect);
            AddExecutor(ExecutorType.Activate, Linkuriboh, () => Ready() && (Card.Location == CardLocation.Grave
                ? Field(Bloom) : Enemy.BattlingMonster != null && Enemy.BattlingMonster.Attack > 0));
            AddExecutor(ExecutorType.Activate, Sheridan, () => Ready()
                && (EnemyBoard() || ActivateDescription == Util.GetStringId(Sheridan, 1)));
            AddExecutor(ExecutorType.Activate, ZombieVampire, () => Ready() && Bot.Deck.Count > 4);
            AddExecutor(ExecutorType.Activate, Beatrice, () => Ready() && CanMill() && MillTarget() != 0);

            AddExecutor(ExecutorType.Activate, World, () => !WorldActive() && Ready());
            AddExecutor(ExecutorType.Activate, Banshee, () => Ready() && !WorldActive() && Live(World));
            AddExecutor(ExecutorType.Activate, Bloom, () => Ready() && (WorldActive() || DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, Domain, DomainEffect);
            AddExecutor(ExecutorType.Activate, Ghost, GhostEffect);
            AddExecutor(ExecutorType.Activate, Shadow, () => Ready() && (Live(Scarlet) || Live(Voivode) || Live(Familiar)));
            // Avoid giving the opponent a free mill unless they are about to deck out.
            AddExecutor(ExecutorType.Activate, Grace, () => Ready() && (Card.Location == CardLocation.Grave
                ? Bot.LifePoints > 2500 && Bot.GetMonstersInMainZone().Count < 5 : Enemy.Deck.Count == 1));
            AddExecutor(ExecutorType.Activate, Scarlet, ScarletEffect);
            AddExecutor(ExecutorType.Activate, Sucker, SuckerEffect);

            // Retainer first: it can trade the searched Grace for Desire.
            // Familiar then trades Ghost for the tribute summon of Shadow.
            AddExecutor(ExecutorType.Activate, Retainer, ServantEffect);
            AddExecutor(ExecutorType.Activate, Desire, DesireEffect);
            AddExecutor(ExecutorType.Activate, Familiar, ServantEffect);
            AddExecutor(ExecutorType.Summon, Ghost, () => DefaultCheckWhetherBotCanSearch()
                && (Bot.Hand.Any(c => c != Card && c.HasSetcode(0x8e)) || Field(Domain)));
            AddExecutor(ExecutorType.SpSummon, Linkuriboh, LinkOne);
            AddExecutor(ExecutorType.Summon, Familiar, () => Field(Domain) && !_familiarRevived);
            AddExecutor(ExecutorType.Activate, OneForOne, () => Ready() && (Live(Familiar) || Live(Bloom))
                && Bot.Hand.Any(c => c.IsMonster() && !c.IsCode(Ghost)));
            AddExecutor(ExecutorType.Summon, UniZombie);
            AddExecutor(ExecutorType.Activate, UniZombie, UniEffect);
            AddExecutor(ExecutorType.Activate, Burial, () => Ready() && CanMill() && MillTarget() != 0);

            AddExecutor(ExecutorType.Summon, Voivode, () => EnemyTributes() > 0 || CheapBodies() >= 2);
            AddExecutor(ExecutorType.Summon, Shadow, () => CheapBodies() > 0 || EnemyTributes() > 0);
            AddExecutor(ExecutorType.Summon, Scarlet, () => Bot.LifePoints > 1000 && HasScarletTarget()
                && (EnemyTributes() > 0 || CheapBodies() > 0));
            AddExecutor(ExecutorType.SpSummon, Sheridan, () => EnemyBoard() && Rank(6));
            AddExecutor(ExecutorType.SpSummon, ZombieVampire, () => Bot.Deck.Count > 4 && Rank(8));
            AddExecutor(ExecutorType.SpSummon, Sucker, MakeSucker);
            AddExecutor(ExecutorType.SpSummon, Beatrice, () => CanMill() && MillTarget() != 0 && Rank(6));
            AddExecutor(ExecutorType.Activate, Mezuki, () => Ready()
                && Bot.Graveyard.Any(c => c.IsMonster() && !c.IsCode(Mezuki)));
            AddExecutor(ExecutorType.SpSummon, YukiOnna, MakeYukiOnna);
            AddExecutor(ExecutorType.Summon, Banshee, () => !WorldActive() && Live(World));
            AddExecutor(ExecutorType.Summon, Bloom, () => Bot.HasInExtra(Linkuriboh));
            AddExecutor(ExecutorType.Summon, Ghost);
            AddExecutor(ExecutorType.Summon, Mezuki, () => Bot.GetMonsterCount() < 2);
            AddExecutor(ExecutorType.Summon, Familiar, () => Bot.Hand.Any(c => c != Card && c.HasSetcode(0x8e)));
            AddExecutor(ExecutorType.MonsterSet, Retainer, () => Bot.GetMonsterCount() == 0);
            FinishRoutes();
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _familiarRevived = _retainerRevived = _ghostSummonUsed = false;
            _usedNegate = _usedBanish = false;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null || card.Location != CardLocation.Grave)
                return;
            if (card.IsCode(Familiar)) _familiarRevived = true;
            if (card.IsCode(Retainer)) _retainerRevived = true;
            if (card.IsCode(Ghost)) _ghostSummonUsed = true;
        }

        private bool WorldActive()
        {
            return Bot.HasInSpellZone(World, true, true) || Enemy.HasInSpellZone(World, true, true);
        }

        private bool CanMill()
        {
            return !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
        }

        private int EnemyTributes()
        {
            if (!Bot.HasInMonstersZone(Sucker, notDisabled: true, faceUp: true))
                return 0;
            return Enemy.GetFaceupMonsters().Count(c => c.HasRace(CardRace.Zombie) || WorldActive());
        }

        private static bool Expendable(ClientCard c)
        {
            return c.Owner == 1 || c.IsCode(Linkuriboh, Retainer, Familiar, Ghost, UniZombie, Banshee, Bloom, Mezuki);
        }

        private int CheapBodies()
        {
            return Bot.GetMonsters().Count(c => Expendable(c) && c.Level != 6);
        }

        // Recalculate the mill from actual resources. After a lost search,
        // Burial/Uni-Zombie may start a fresh line with either servant.
        private int MillTarget()
        {
            if (Field(Sucker) && Grave(Scarlet) && Bot.HasInDeck(Mezuki) && Duel.Player == 0)
                return Mezuki;
            if (!WorldActive() && !Hand(World) && !Grave(Banshee) && Bot.HasInDeck(Banshee) && Bot.HasInDeck(World))
                return Banshee;
            if (WorldActive() && !Field(Doomking) && !Grave(Doomking) && Bot.HasInDeck(Doomking))
                return Bot.HasInDeck(Bloom) && Bot.GetMonstersInMainZone().Count < 5 ? Bloom : Doomking;
            if (Bot.HasInDeck(Mezuki) && Bot.Graveyard.Any(c => c.IsCode(Scarlet, Doomking, Grace, Voivode, Sucker)))
                return Mezuki;
            if (!_familiarRevived && !Grave(Familiar) && Bot.HasInDeck(Familiar) && CanFeedServant())
                return Familiar;
            if (!_retainerRevived && !Grave(Retainer) && Bot.HasInDeck(Retainer) && CanFeedServant())
                return Retainer;
            if (!Grave(Ghost) && Bot.HasInDeck(Ghost) && (Hand(Shadow) || Hand(Voivode) || Hand(Scarlet)))
                return Ghost;
            if (Bot.HasInDeck(Mezuki)) return Mezuki;
            return Bot.HasInDeck(Bloom) ? Bloom : 0;
        }

        private bool DomainEffect()
        {
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(Domain) && Ready();
            if (ActivateDescription == Util.GetStringId(Domain, 1))
                return true;
            return Ready() && Bot.LifePoints > 1000 && Bot.Hand.Any(c => c.IsMonster() && c.HasSetcode(0x8e));
        }

        private bool SuckerEffect()
        {
            if (!Ready() || Bot.Deck.Count == 0)
                return false;
            if (ActivateDescription == Util.GetStringId(Sucker, 1))
                return true;
            // Revive a monster on the opponent's side only with a tribute
            // lined up. Sucker itself turns that monster into a Zombie.
            return ActivateDescription == Util.GetStringId(Sucker, 0) && Duel.Player == 0
                && Grave(Ghost) && !_ghostSummonUsed && Bot.LifePoints > 500 && EnemyTributes() == 0
                && (Hand(Shadow) || Hand(Scarlet) && HasScarletTarget() || Hand(Voivode) && CheapBodies() > 0);
        }

        private bool GhostEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return DefaultCheckWhetherBotCanSearch() && CanMill();
            if (Card.Location != CardLocation.Grave || Bot.LifePoints <= 500 || _ghostSummonUsed)
                return false;
            int opposing = EnemyTributes();
            int available = opposing + CheapBodies();
            bool canSummon = (Hand(Voivode) && available >= 2) || (available >= 1
                && (Hand(Shadow) || (Hand(Scarlet) && HasScarletTarget() && Bot.LifePoints > 1500)));
            if (Duel.Player == 1)
                return canSummon && (opposing > 0 || (Hand(Voivode) && Enemy.Graveyard.Any(c => c.IsMonster())));
            // Spend Domain's extra Normal Summon first if still offered.
            if (Duel.MainPhase.SummonableCards.Any(c => c.IsCode(Shadow, Scarlet, Voivode)))
                return false;
            if (WorldActive() && Field(Sucker) && opposing == 0 && Hand(Voivode))
                return false;
            // A quick Normal Summon resolving in the middle of a chain
            // misses Shadow Vampire's optional "when" trigger.
            if (DefaultCheckWhetherBotCanSearch() && Bot.LifePoints > 1000
                && ((!_retainerRevived && Grave(Retainer)) || (!_familiarRevived && Grave(Familiar))) && CanFeedServant())
                return false;
            return canSummon && Duel.CurrentChain.Count == 0;
        }

        // Preserve the Ghost + Familiar pair for Sucker. Recheck the field between
        // prompts so removing Zombie World puts the ordinary Shadow route back in play.
        private bool CanPrepareSucker()
        {
            return Duel.Player == 0 && !_ghostSummonUsed && WorldActive() && Field(Ghost)
                && !Field(Sucker) && Bot.HasInExtra(Sucker) && Bot.LifePoints > (Field(Familiar) ? 500 : 1000)
                && DefaultCheckWhetherBotCanSearch() && Live(Voivode);
        }

        private bool HoldVoivode()
        {
            return WorldActive() && Hand(Voivode) && Bot.LifePoints > 500 && !_ghostSummonUsed
                && (Bot.HasInMonstersZone(Sucker, notDisabled: true, faceUp: true) && Grave(Ghost)
                    || Field(Ghost) && Field(Familiar) && Bot.HasInExtra(Sucker));
        }

        private bool CanFeedServant()
        {
            return !HoldVoivode() && (Bot.Hand.Any(c => c.HasSetcode(0x8e)) || Field(Ghost) || Field(Domain));
        }

        private bool ServantEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Bot.LifePoints > 500 && DefaultCheckWhetherBotCanSearch();
            if (Card.Location != CardLocation.Grave || !CanFeedServant())
                return false;
            if (Card.IsCode(Familiar) ? _familiarRevived : _retainerRevived)
                return false;
            if (Card.IsCode(Retainer) && CanPrepareSucker() && !_familiarRevived
                && Grave(Familiar) && (Hand(Scarlet) || Hand(Grace)))
                return false;
            return Bot.LifePoints > 500 && (DefaultCheckWhetherBotCanSearch() || Field(Ghost) && Hand(Shadow));
        }

        private bool HasScarletTarget()
        {
            return Bot.Graveyard.Any(c => c.IsMonster() && c.HasSetcode(0x8e) && !c.IsCode(Scarlet));
        }

        private bool ScarletEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(Scarlet, 1))
                return true;
            // Keep the revive for after Mezuki brings Scarlet back with
            // Sucker present on the Domain + Familiar line.
            return Bot.LifePoints > 1000 && HasScarletTarget()
                && !Bot.GetFaceupMonsters().Any(c => c.IsCode(Familiar) && c.Level == 6 && Grave(Grace));
        }

        private bool VoivodeEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return CheapBodies() >= 2;
            if (ActivateDescription == Util.GetStringId(Voivode, 1))
                return Respond();
            return ActivateDescription == Util.GetStringId(Voivode, 0)
                || (Duel.CurrentChain.Count == 0 && Enemy.Graveyard.Any(c => c.IsMonster()));
        }

        private bool DoomkingEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return Duel.Phase == DuelPhase.Standby;
            if (Respond())
                return !_usedNegate || (!_usedBanish && (Enemy.GetMonsterCount() > 0 || Enemy.Graveyard.Any(c => c.IsMonster())));
            // A friendly Zombie can also trigger Doomking. Only chain to it
            // while the banish option remains and an opposing body exists.
            return !_usedBanish && Duel.LastChainPlayer == 0 && Duel.GetCurrentChainCard() != null
                && Enemy.GetMonsterCount() > 0;
        }

        private bool FrauleinEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || ActivateDescription == Util.GetStringId(Fraulein, 2))
                return true;
            ClientCard ours = Bot.BattlingMonster;
            ClientCard theirs = Enemy.BattlingMonster;
            if (ours == null || theirs == null)
                return false;
            int difference = theirs.GetDefensePower() - ours.GetDefensePower();
            int payment = (difference / 100 + 1) * 100;
            if (difference < 0 || payment > 3000 || payment >= Bot.LifePoints)
                return false;
            AI.SelectNumber(payment);
            return true;
        }

        private bool UniEffect()
        {
            if (!Ready() || !CanMill())
                return false;
            if (ActivateDescription == Util.GetStringId(UniZombie, 0))
                return Bot.Hand.Any(c => c.IsCode(Grace, Mezuki, Banshee, Bloom, Doomking, Familiar, Retainer));
            return ActivateDescription == Util.GetStringId(UniZombie, 1) && MillTarget() != 0;
        }

        private bool WantLevel()
        {
            return (Field(Ghost) && !_familiarRevived && Bot.HasInDeck(Familiar))
                || (Field(Familiar) && !Grave(Grace) && Bot.HasInDeck(Grace))
                || (!_retainerRevived && Bot.HasInDeck(Retainer) && CanFeedServant());
        }

        private bool DesireEffect()
        {
            return Ready() && CanMill() && (WantLevel() || (CheapBodies() > 0
                && (Grave(Scarlet) || Grave(Voivode) || Grave(Grace) || Grave(Sucker))));
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == Familiar || cardId == Retainer || cardId == Bloom)
                && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        private bool LinkOne()
        {
            ClientCard material = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Level == 1
                && (c.IsCode(Bloom) || (c.IsCode(Familiar) && !_familiarRevived && CanFeedServant())));
            if (material == null)
                return false;
            AI.SelectMaterials(material, HintMsg.LinkMaterial);
            return true;
        }

        private bool Rank(int level)
        {
            // Both Vampire Xyz monsters accept stolen monsters with a
            // Level. Beatrice needs two actual sixes.
            bool stolen = !Card.IsCode(Beatrice);
            List<ClientCard> pair = Bot.GetFaceupMonsters()
                .Where(c => c.Level == level || (stolen && c.Owner == 1 && c.Level > 0))
                .Where(c => !c.IsCode(Shadow) || Card.IsCode(Sheridan, ZombieVampire))
                .OrderBy(c => c.Owner == 1 ? 0 : c.IsCode(Familiar, Grace) ? 1 : c.IsCode(Doomking) ? 3 : 2)
                .Take(2).ToList();
            if (pair.Count != 2 || (level == 8 && pair.Any(c => c.IsCode(Doomking)) && WorldActive()))
                return false;
            AI.SelectMaterials(pair, HintMsg.XyzMaterial);
            return true;
        }

        private bool MakeSucker()
        {
            if (Field(Sucker))
                return false;
            List<ClientCard> zombies = Bot.GetFaceupMonsters().Where(c => c.HasRace(CardRace.Zombie)
                && (Expendable(c) || c.IsCode(Shadow, Scarlet, Grace))).ToList();
            bool domainRoute = zombies.Any(c => c.IsCode(Familiar) && c.Level == 6)
                && Field(Grace) && Field(Shadow) && Field(Scarlet);
            if (HoldVoivode())
                zombies = zombies.Where(c => c.IsCode(Ghost, Familiar)).ToList();
            else if (domainRoute)
                zombies = zombies.Where(c => c.IsCode(Shadow, Scarlet)).ToList();
            else
            {
                if (zombies.Count(c => c.Level == 6) >= 2 && Bot.HasInExtra(Beatrice))
                    zombies.RemoveAll(c => c.Level == 6);
                if (zombies.Any(c => c.IsCode(Ghost)) && !_retainerRevived && Grave(Retainer) && CanFeedServant())
                    return false;
            }
            List<ClientCard> materials = zombies.OrderBy(c => c.Attack).Take(2).ToList();
            if (materials.Count < 2)
                return false;
            AI.SelectMaterials(materials, HintMsg.LinkMaterial);
            return true;
        }

        private bool MakeYukiOnna()
        {
            if (!Field(Sucker) || (WorldActive() && Grave(Ghost) && (Hand(Shadow) || Hand(Voivode) || Hand(Scarlet))))
                return false;
            List<ClientCard> bodies = Bot.GetFaceupMonsters().Where(c => c.HasRace(CardRace.Zombie)
                && c.IsCode(Sucker, Scarlet, Shadow, Retainer, Familiar, Ghost, UniZombie, Mezuki))
                .OrderByDescending(c => c.IsCode(Sucker)).ThenBy(c => c.Attack).Take(3).ToList();
            if (bodies.Count != 3 || !bodies[0].IsCode(Sucker))
                return false;
            AI.SelectMaterials(bodies, HintMsg.LinkMaterial);
            return true;
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // The core includes legal opposing Zombies only while Sucker's
            // continuous effect applies. Preserve the Level 6 made by Desire.
            var ordered = cards.Distinct().OrderBy(c => c.Controller == 1 ? 0 : c.Level == 6 ? 4 :
                c.IsCode(Familiar, Retainer) ? 1 : Expendable(c) ? 2 : 3)
                .ThenBy(c => c.Controller == 1 ? (c.IsFaceup() ? -c.Attack : 0) : c.Attack).ToList();
            return AI.FindTributeSelection(ordered, min, max);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null)
            {
                int choice = -1;
                if (link.IsActivateCode(Desire))
                    choice = options.IndexOf(Util.GetStringId(Desire, WantLevel() ? 0 : 1));
                if (link.IsActivateCode(Bloom))
                    choice = options.IndexOf(1152); // Special Summon instead of adding to hand.
                if (link.IsActivateCode(Doomking))
                {
                    bool friendly = Duel.SolvingChainIndex >= 2
                        && Duel.CurrentChainInfo[Duel.SolvingChainIndex - 2].ActivatePlayer == 0;
                    int negate = options.IndexOf(Util.GetStringId(Doomking, 1));
                    int banish = options.IndexOf(Util.GetStringId(Doomking, 2));
                    choice = friendly || negate < 0 ? banish : negate;
                    if (choice >= 0)
                    {
                        if (choice == negate) _usedNegate = true;
                        if (choice == banish) _usedBanish = true;
                    }
                }
                if (choice >= 0)
                    return choice;
            }
            return base.OnSelectOption(options);
        }

        private int GhostSearch()
        {
            if (WorldActive() && Field(Sucker) && !Hand(Voivode))
                return Voivode;
            if (CanPrepareSucker() && !_familiarRevived && Grave(Familiar))
                return Bot.HasInDeck(Scarlet) ? Scarlet : Grace;
            return Field(Familiar) || Hand(Grace) || !Live(Scarlet) || Bot.LifePoints <= 3500 ? Shadow : Grace;
        }

        private int FamiliarSearch()
        {
            if (WorldActive() && (Field(Sucker) || CanPrepareSucker() && Field(Familiar)))
                return Voivode;
            if (!_ghostSummonUsed && Grave(Ghost))
                return !Hand(Shadow) ? Shadow : Voivode;
            if (!Field(Ghost) && !Hand(Ghost) && !Grave(Ghost))
                return Ghost;
            return !Hand(Shadow) ? Shadow : Fraulein;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == Ghost)
            {
                if (hint == HintMsg.Summon)
                    return Prefer(cards, min, max, EnemyTributes() >= 2 ? Voivode : Shadow, Scarlet, Voivode, Ghost);
                if (hint == HintMsg.AddToHand)
                    return Prefer(cards, min, max, GhostSearch(), Shadow, Scarlet, Voivode, Fraulein);
                if (hint == HintMsg.ToGrave)
                {
                    if (cards.All(c => c.Location == CardLocation.Deck))
                        return Prefer(cards, min, max, _retainerRevived ? Familiar : Retainer, Familiar);
                    if (CanPrepareSucker() && !_familiarRevived && Hand(Familiar))
                        return Prefer(cards, min, max, Familiar, Retainer, Grace, Ghost);
                    return Prefer(cards, min, max, Retainer, Grace, Ghost, Familiar, Domain, Fraulein, Scarlet, Voivode, Shadow, Domination, Desire);
                }
            }
            if (source == Familiar || source == Retainer)
            {
                if (hint == HintMsg.ToGrave)
                {
                    if (source == Retainer)
                        return Prefer(cards, min, max, Grace, Ghost, Domain, Familiar, Fraulein, Scarlet, Domination);
                    if (CanPrepareSucker())
                        return Prefer(cards, min, max, Scarlet, Grace, Retainer, Domain, Ghost);
                    return Prefer(cards, min, max, Field(Ghost) ? Ghost : Domain, Grace, Retainer, Ghost, Fraulein, Domination);
                }
                if (hint == HintMsg.AddToHand)
                {
                    if (source == Familiar)
                        return Prefer(cards, min, max, FamiliarSearch(), Shadow, Voivode, Scarlet, Ghost, Fraulein);
                    int spell = !Hand(Desire) && (Field(Ghost) || Field(Familiar)) ? Desire
                        : !Field(Domain) && !Hand(Domain) && Hand(Ghost) ? Domain : Domination;
                    return Prefer(cards, min, max, spell, Domination, Desire, Domain);
                }
            }
            if (source == Desire)
            {
                if (hint == HintMsg.Faceup)
                    return Prefer(cards, min, max, Ghost, Familiar, UniZombie, Retainer);
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, Scarlet, Voivode, Sucker, Grace, Familiar, Retainer);
                if (hint == HintMsg.ToGrave && cards.All(c => c.Location == CardLocation.Deck))
                {
                    int mill = Field(Ghost) && !_familiarRevived ? Familiar : Field(Familiar) ? Grace : Retainer;
                    return Prefer(cards, min, max, mill, Retainer, Grace, Familiar, Ghost);
                }
                if (hint == HintMsg.ToGrave)
                    return Prefer(cards, min, max, Ghost, Linkuriboh, Retainer, Familiar, UniZombie);
            }
            if (source == Linkuriboh && hint == HintMsg.Release)
                return Prefer(cards, min, max, Bloom);
            if (source == Sucker && hint == HintMsg.SpSummon && min <= 1 && max >= 1 && cards.Count > 0)
                return cards.OrderBy(c => c.Defense).ThenBy(c => c.Attack).Take(1).ToList();
            if (source == Shadow)
                return Prefer(cards, min, max, Scarlet, Grace, Voivode, Familiar, Retainer);
            if (source == Scarlet && cards.Any(c => c.Controller == 0))
                return Prefer(cards, min, max, Shadow, Voivode, Fraulein, Familiar, Retainer, Ghost, Grace);
            if (source == Mezuki)
                return Prefer(cards, min, max, Scarlet, Doomking, Voivode, Sucker, Grace, Shadow, UniZombie, Familiar);
            if (source == Bloom)
                return Prefer(cards, min, max, WorldActive() ? Doomking : Shadow, Scarlet, Voivode, Fraulein, Grace);
            if (source == OneForOne)
            {
                if (hint == HintMsg.ToGrave)
                    return Prefer(cards, min, max, Banshee, Grace, Mezuki, Doomking, Bloom, Retainer, Familiar, Scarlet);
                return Prefer(cards, min, max, WorldActive() ? Bloom : Familiar, Familiar, Bloom);
            }
            if (source == UniZombie)
            {
                if (hint == HintMsg.Faceup)
                    return Prefer(cards, min, max, UniZombie);
                if (cards.All(c => c.Location == CardLocation.Hand))
                    return Prefer(cards, min, max, Banshee, Mezuki, Doomking, Bloom, Grace, Retainer, Familiar);
            }
            if ((source == Burial || source == Beatrice || source == UniZombie)
                && cards.All(c => c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, MillTarget(), Banshee, Bloom, Mezuki, Ghost, Retainer, Familiar);
            if (source == Voivode && hint == HintMsg.Release)
                return Prefer(cards, min, max, Retainer, Familiar, Ghost, Linkuriboh);
            if (source == Voivode && hint == HintMsg.SpSummon && max > 0)
            {
                var revivals = cards.Where(c => c.Controller == 1 && c.Location == CardLocation.Grave)
                    .Distinct().OrderByDescending(c => c.Level > 0).ThenByDescending(c => c.Attack).Take(max).ToList();
                return revivals.Count >= Math.Max(1, min) ? revivals : null;
            }
            if (source == ZombieVampire && hint == HintMsg.SpSummon && min <= 1 && max > 0 && cards.Count > 0)
                return cards.OrderByDescending(c => c.IsCode(Doomking, Scarlet)).ThenByDescending(c => c.Attack).Take(1).ToList();
            if (source == Sheridan || source == YukiOnna || source == Doomking || source == Fraulein || source == Scarlet)
                return Threat(cards, min, max);
            return null;
        }
    }
}
