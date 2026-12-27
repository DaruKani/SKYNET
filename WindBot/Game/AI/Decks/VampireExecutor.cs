using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Vampire", "AI_Vampire")]
    public sealed class VampireExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Ghost = 90299015; // Vampire Ghost
            public const int Familiar = 34250214; // Vampire Familiar
            public const int Retainer = 70645913; // Vampire Retainer
            public const int Grace = 40607210; // Vampire Grace
            public const int Shadow = 14212201; // Shadow Vampire
            public const int Scarlet = 79523365; // Vampire Scarlet Scourge
            public const int Voivode = 4918855; // Vampire Voivode
            public const int Fraulein = 6039967; // Vampire Fraulein
            public const int Doomking = 39185163; // Doomking Balerdroch
            public const int Banshee = 66570171; // Necroworld Banshee
            public const int UniZombie = 49959355; // Uni-Zombie
            public const int Mezuki = 92826944; // Mezuki
            public const int Bloom = 92964816; // Glow-Up Bloom
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Domain = 5795882; // Vampire's Domain
            public const int Desire = 69700783; // Vampire's Desire
            public const int World = 4064256; // Zombie World
            public const int Burial = 81439173; // Foolish Burial
            public const int OneForOne = 2295440; // One for One
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int Domination = 68688135; // Vampire Domination

            // Extra Deck
            public const int Linkuriboh = 41999284; // Linkuriboh
            public const int Sucker = 37129797; // Vampire Sucker
            public const int YukiOnna = 2645637; // Yuki-Onna, the Absolute Zero Mayakashi
            public const int ZombieVampire = 73082255; // The Zombie Vampire
            public const int Sheridan = 32302078; // Dhampir Vampire Sheridan
            public const int Beatrice = 27552504; // Beatrice, Lady of the Eternal
        }

        private bool _familiarRevived;
        private bool _retainerRevived;
        private bool _ghostSummonUsed;
        private bool _usedNegate;
        private bool _usedBanish;

        public VampireExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Voivode, VoivodeEffect);
            AddExecutor(ExecutorType.Activate, CardId.Doomking, DoomkingEffect);
            AddExecutor(ExecutorType.Activate, CardId.Domination, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, CardId.YukiOnna, () => Ready()
                && Enemy.GetFaceupMonsters().Any(c => c.Attack > 0));
            AddExecutor(ExecutorType.Activate, CardId.Fraulein, FrauleinEffect);
            AddExecutor(ExecutorType.Activate, CardId.Linkuriboh, () => Ready() && (Card.Location == CardLocation.Grave
                ? Field(CardId.Bloom) : Enemy.BattlingMonster != null && Enemy.BattlingMonster.Attack > 0));
            AddExecutor(ExecutorType.Activate, CardId.Sheridan, () => Ready()
                && (EnemyBoard() || ActivateDescription == Util.GetStringId(CardId.Sheridan, 1)));
            AddExecutor(ExecutorType.Activate, CardId.ZombieVampire, () => Ready() && Bot.Deck.Count > 4);
            AddExecutor(ExecutorType.Activate, CardId.Beatrice, () => Ready() && CanMill() && MillTarget() != 0);

            AddExecutor(ExecutorType.Activate, CardId.World, () => !WorldActive() && Ready());
            AddExecutor(ExecutorType.Activate, CardId.Banshee, () => Ready() && !WorldActive() && Live(CardId.World));
            AddExecutor(ExecutorType.Activate, CardId.Bloom, () => Ready() && (WorldActive() || DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, CardId.Domain, DomainEffect);
            AddExecutor(ExecutorType.Activate, CardId.Ghost, GhostEffect);
            AddExecutor(ExecutorType.Activate, CardId.Shadow, () => Ready() && (Live(CardId.Scarlet) || Live(CardId.Voivode) || Live(CardId.Familiar)));
            // Avoid giving the opponent a free mill unless they are about to deck out.
            AddExecutor(ExecutorType.Activate, CardId.Grace, () => Ready() && (Card.Location == CardLocation.Grave
                ? Bot.LifePoints > 2500 && Bot.GetMonstersInMainZone().Count < 5 : Enemy.Deck.Count == 1));
            AddExecutor(ExecutorType.Activate, CardId.Scarlet, ScarletEffect);
            AddExecutor(ExecutorType.Activate, CardId.Sucker, SuckerEffect);

            // Retainer first: it can trade the searched Grace for Desire.
            // Familiar then trades Ghost for the tribute summon of Shadow.
            AddExecutor(ExecutorType.Activate, CardId.Retainer, ServantEffect);
            AddExecutor(ExecutorType.Activate, CardId.Desire, DesireEffect);
            AddExecutor(ExecutorType.Activate, CardId.Familiar, ServantEffect);
            AddExecutor(ExecutorType.Summon, CardId.Ghost, () => DefaultCheckWhetherBotCanSearch()
                && (Bot.Hand.Any(c => c != Card && c.HasSetcode(0x8e)) || Field(CardId.Domain)));
            AddExecutor(ExecutorType.SpSummon, CardId.Linkuriboh, LinkOne);
            AddExecutor(ExecutorType.Summon, CardId.Familiar, () => Field(CardId.Domain) && !_familiarRevived);
            AddExecutor(ExecutorType.Activate, CardId.OneForOne, () => Ready() && (Live(CardId.Familiar) || Live(CardId.Bloom))
                && Bot.Hand.Any(c => c.IsMonster() && !c.IsCode(CardId.Ghost)));
            AddExecutor(ExecutorType.Summon, CardId.UniZombie);
            AddExecutor(ExecutorType.Activate, CardId.UniZombie, UniEffect);
            AddExecutor(ExecutorType.Activate, CardId.Burial, () => Ready() && CanMill() && MillTarget() != 0);

            AddExecutor(ExecutorType.Summon, CardId.Voivode, () => EnemyTributes() > 0 || CheapBodies() >= 2);
            AddExecutor(ExecutorType.Summon, CardId.Shadow, () => CheapBodies() > 0 || EnemyTributes() > 0);
            AddExecutor(ExecutorType.Summon, CardId.Scarlet, () => Bot.LifePoints > 1000 && HasScarletTarget()
                && (EnemyTributes() > 0 || CheapBodies() > 0));
            AddExecutor(ExecutorType.SpSummon, CardId.Sheridan, () => EnemyBoard() && Rank(6));
            AddExecutor(ExecutorType.SpSummon, CardId.ZombieVampire, () => Bot.Deck.Count > 4 && Rank(8));
            AddExecutor(ExecutorType.SpSummon, CardId.Sucker, MakeSucker);
            AddExecutor(ExecutorType.SpSummon, CardId.Beatrice, () => CanMill() && MillTarget() != 0 && Rank(6));
            AddExecutor(ExecutorType.Activate, CardId.Mezuki, () => Ready()
                && Bot.Graveyard.Any(c => c.IsMonster() && !c.IsCode(CardId.Mezuki)));
            AddExecutor(ExecutorType.SpSummon, CardId.YukiOnna, MakeYukiOnna);
            AddExecutor(ExecutorType.Summon, CardId.Banshee, () => !WorldActive() && Live(CardId.World));
            AddExecutor(ExecutorType.Summon, CardId.Bloom, () => Bot.HasInExtra(CardId.Linkuriboh));
            AddExecutor(ExecutorType.Summon, CardId.Ghost);
            AddExecutor(ExecutorType.Summon, CardId.Mezuki, () => Bot.GetMonsterCount() < 2);
            AddExecutor(ExecutorType.Summon, CardId.Familiar, () => Bot.Hand.Any(c => c != Card && c.HasSetcode(0x8e)));
            AddExecutor(ExecutorType.MonsterSet, CardId.Retainer, () => Bot.GetMonsterCount() == 0);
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
            if (card.IsCode(CardId.Familiar)) _familiarRevived = true;
            if (card.IsCode(CardId.Retainer)) _retainerRevived = true;
            if (card.IsCode(CardId.Ghost)) _ghostSummonUsed = true;
        }

        private bool WorldActive()
        {
            return Bot.HasInSpellZone(CardId.World, true, true) || Enemy.HasInSpellZone(CardId.World, true, true);
        }

        private bool CanMill()
        {
            return !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck);
        }

        private int EnemyTributes()
        {
            if (!Bot.HasInMonstersZone(CardId.Sucker, notDisabled: true, faceUp: true))
                return 0;
            return Enemy.GetFaceupMonsters().Count(c => c.HasRace(CardRace.Zombie) || WorldActive());
        }

        private static bool Expendable(ClientCard c)
        {
            return c.Owner == 1 || c.IsCode(CardId.Linkuriboh, CardId.Retainer, CardId.Familiar, CardId.Ghost, CardId.UniZombie, CardId.Banshee, CardId.Bloom, CardId.Mezuki);
        }

        private int CheapBodies()
        {
            return Bot.GetMonsters().Count(c => Expendable(c) && c.Level != 6);
        }

        // Recalculate the mill from actual resources. After a lost search,
        // Burial/Uni-Zombie may start a fresh line with either servant.
        private int MillTarget()
        {
            if (Field(CardId.Sucker) && Grave(CardId.Scarlet) && Bot.HasInDeck(CardId.Mezuki) && Duel.Player == 0)
                return CardId.Mezuki;
            if (!WorldActive() && !Hand(CardId.World) && !Grave(CardId.Banshee) && Bot.HasInDeck(CardId.Banshee) && Bot.HasInDeck(CardId.World))
                return CardId.Banshee;
            if (WorldActive() && !Field(CardId.Doomking) && !Grave(CardId.Doomking) && Bot.HasInDeck(CardId.Doomking))
                return Bot.HasInDeck(CardId.Bloom) && Bot.GetMonstersInMainZone().Count < 5 ? CardId.Bloom : CardId.Doomking;
            if (Bot.HasInDeck(CardId.Mezuki) && Bot.Graveyard.Any(c => c.IsCode(CardId.Scarlet, CardId.Doomking, CardId.Grace, CardId.Voivode, CardId.Sucker)))
                return CardId.Mezuki;
            if (!_familiarRevived && !Grave(CardId.Familiar) && Bot.HasInDeck(CardId.Familiar) && CanFeedServant())
                return CardId.Familiar;
            if (!_retainerRevived && !Grave(CardId.Retainer) && Bot.HasInDeck(CardId.Retainer) && CanFeedServant())
                return CardId.Retainer;
            if (!Grave(CardId.Ghost) && Bot.HasInDeck(CardId.Ghost) && (Hand(CardId.Shadow) || Hand(CardId.Voivode) || Hand(CardId.Scarlet)))
                return CardId.Ghost;
            if (Bot.HasInDeck(CardId.Mezuki)) return CardId.Mezuki;
            return Bot.HasInDeck(CardId.Bloom) ? CardId.Bloom : 0;
        }

        private bool DomainEffect()
        {
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Domain) && Ready();
            if (ActivateDescription == Util.GetStringId(CardId.Domain, 1))
                return true;
            return Ready() && Bot.LifePoints > 1000 && Bot.Hand.Any(c => c.IsMonster() && c.HasSetcode(0x8e));
        }

        private bool SuckerEffect()
        {
            if (!Ready() || Bot.Deck.Count == 0)
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Sucker, 1))
                return true;
            // Revive a monster on the opponent's side only with a tribute
            // lined up. Sucker itself turns that monster into a Zombie.
            return ActivateDescription == Util.GetStringId(CardId.Sucker, 0) && Duel.Player == 0
                && Grave(CardId.Ghost) && !_ghostSummonUsed && Bot.LifePoints > 500 && EnemyTributes() == 0
                && (Hand(CardId.Shadow) || Hand(CardId.Scarlet) && HasScarletTarget() || Hand(CardId.Voivode) && CheapBodies() > 0);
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
            bool canSummon = (Hand(CardId.Voivode) && available >= 2) || (available >= 1
                && (Hand(CardId.Shadow) || (Hand(CardId.Scarlet) && HasScarletTarget() && Bot.LifePoints > 1500)));
            if (Duel.Player == 1)
                return canSummon && (opposing > 0 || (Hand(CardId.Voivode) && Enemy.Graveyard.Any(c => c.IsMonster())));
            // Spend Domain's extra Normal Summon first if still offered.
            if (Duel.MainPhase.SummonableCards.Any(c => c.IsCode(CardId.Shadow, CardId.Scarlet, CardId.Voivode)))
                return false;
            if (WorldActive() && Field(CardId.Sucker) && opposing == 0 && Hand(CardId.Voivode))
                return false;
            // A quick Normal Summon resolving in the middle of a chain
            // misses Shadow Vampire's optional "when" trigger.
            if (DefaultCheckWhetherBotCanSearch() && Bot.LifePoints > 1000
                && ((!_retainerRevived && Grave(CardId.Retainer)) || (!_familiarRevived && Grave(CardId.Familiar))) && CanFeedServant())
                return false;
            return canSummon && Duel.CurrentChain.Count == 0;
        }

        // Preserve the Ghost + Familiar pair for Sucker. Recheck the field between
        // prompts so removing Zombie World puts the ordinary Shadow route back in play.
        private bool CanPrepareSucker()
        {
            return Duel.Player == 0 && !_ghostSummonUsed && WorldActive() && Field(CardId.Ghost)
                && !Field(CardId.Sucker) && Bot.HasInExtra(CardId.Sucker) && Bot.LifePoints > (Field(CardId.Familiar) ? 500 : 1000)
                && DefaultCheckWhetherBotCanSearch() && Live(CardId.Voivode);
        }

        private bool HoldVoivode()
        {
            return WorldActive() && Hand(CardId.Voivode) && Bot.LifePoints > 500 && !_ghostSummonUsed
                && (Bot.HasInMonstersZone(CardId.Sucker, notDisabled: true, faceUp: true) && Grave(CardId.Ghost)
                    || Field(CardId.Ghost) && Field(CardId.Familiar) && Bot.HasInExtra(CardId.Sucker));
        }

        private bool CanFeedServant()
        {
            return !HoldVoivode() && (Bot.Hand.Any(c => c.HasSetcode(0x8e)) || Field(CardId.Ghost) || Field(CardId.Domain));
        }

        private bool ServantEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.MonsterZone)
                return Bot.LifePoints > 500 && DefaultCheckWhetherBotCanSearch();
            if (Card.Location != CardLocation.Grave || !CanFeedServant())
                return false;
            if (Card.IsCode(CardId.Familiar) ? _familiarRevived : _retainerRevived)
                return false;
            if (Card.IsCode(CardId.Retainer) && CanPrepareSucker() && !_familiarRevived
                && Grave(CardId.Familiar) && (Hand(CardId.Scarlet) || Hand(CardId.Grace)))
                return false;
            return Bot.LifePoints > 500 && (DefaultCheckWhetherBotCanSearch() || Field(CardId.Ghost) && Hand(CardId.Shadow));
        }

        private bool HasScarletTarget()
        {
            return Bot.Graveyard.Any(c => c.IsMonster() && c.HasSetcode(0x8e) && !c.IsCode(CardId.Scarlet));
        }

        private bool ScarletEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Scarlet, 1))
                return true;
            // Keep the revive for after Mezuki brings Scarlet back with
            // Sucker present on the Domain + Familiar line.
            return Bot.LifePoints > 1000 && HasScarletTarget()
                && !Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Familiar) && c.Level == 6 && Grave(CardId.Grace));
        }

        private bool VoivodeEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return CheapBodies() >= 2;
            if (ActivateDescription == Util.GetStringId(CardId.Voivode, 1))
                return Respond();
            return ActivateDescription == Util.GetStringId(CardId.Voivode, 0)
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
            if (Card.Location == CardLocation.Hand || ActivateDescription == Util.GetStringId(CardId.Fraulein, 2))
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
            if (ActivateDescription == Util.GetStringId(CardId.UniZombie, 0))
                return Bot.Hand.Any(c => c.IsCode(CardId.Grace, CardId.Mezuki, CardId.Banshee, CardId.Bloom, CardId.Doomking, CardId.Familiar, CardId.Retainer));
            return ActivateDescription == Util.GetStringId(CardId.UniZombie, 1) && MillTarget() != 0;
        }

        private bool WantLevel()
        {
            return (Field(CardId.Ghost) && !_familiarRevived && Bot.HasInDeck(CardId.Familiar))
                || (Field(CardId.Familiar) && !Grave(CardId.Grace) && Bot.HasInDeck(CardId.Grace))
                || (!_retainerRevived && Bot.HasInDeck(CardId.Retainer) && CanFeedServant());
        }

        private bool DesireEffect()
        {
            return Ready() && CanMill() && (WantLevel() || (CheapBodies() > 0
                && (Grave(CardId.Scarlet) || Grave(CardId.Voivode) || Grave(CardId.Grace) || Grave(CardId.Sucker))));
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == CardId.Familiar || cardId == CardId.Retainer || cardId == CardId.Bloom)
                && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        private bool LinkOne()
        {
            ClientCard material = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Level == 1
                && (c.IsCode(CardId.Bloom) || (c.IsCode(CardId.Familiar) && !_familiarRevived && CanFeedServant())));
            if (material == null)
                return false;
            AI.SelectMaterials(material, HintMsg.LinkMaterial);
            return true;
        }

        private bool Rank(int level)
        {
            // Both Vampire Xyz monsters accept stolen monsters with a
            // Level. Beatrice needs two actual sixes.
            bool stolen = !Card.IsCode(CardId.Beatrice);
            List<ClientCard> pair = Bot.GetFaceupMonsters()
                .Where(c => c.Level == level || (stolen && c.Owner == 1 && c.Level > 0))
                .Where(c => !c.IsCode(CardId.Shadow) || Card.IsCode(CardId.Sheridan, CardId.ZombieVampire))
                .OrderBy(c => c.Owner == 1 ? 0 : c.IsCode(CardId.Familiar, CardId.Grace) ? 1 : c.IsCode(CardId.Doomking) ? 3 : 2)
                .Take(2).ToList();
            if (pair.Count != 2 || (level == 8 && pair.Any(c => c.IsCode(CardId.Doomking)) && WorldActive()))
                return false;
            AI.SelectMaterials(pair, HintMsg.XyzMaterial);
            return true;
        }

        private bool MakeSucker()
        {
            if (Field(CardId.Sucker))
                return false;
            List<ClientCard> zombies = Bot.GetFaceupMonsters().Where(c => c.HasRace(CardRace.Zombie)
                && (Expendable(c) || c.IsCode(CardId.Shadow, CardId.Scarlet, CardId.Grace))).ToList();
            bool domainRoute = zombies.Any(c => c.IsCode(CardId.Familiar) && c.Level == 6)
                && Field(CardId.Grace) && Field(CardId.Shadow) && Field(CardId.Scarlet);
            if (HoldVoivode())
                zombies = zombies.Where(c => c.IsCode(CardId.Ghost, CardId.Familiar)).ToList();
            else if (domainRoute)
                zombies = zombies.Where(c => c.IsCode(CardId.Shadow, CardId.Scarlet)).ToList();
            else
            {
                if (zombies.Count(c => c.Level == 6) >= 2 && Bot.HasInExtra(CardId.Beatrice))
                    zombies.RemoveAll(c => c.Level == 6);
                if (zombies.Any(c => c.IsCode(CardId.Ghost)) && !_retainerRevived && Grave(CardId.Retainer) && CanFeedServant())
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
            if (!Field(CardId.Sucker) || (WorldActive() && Grave(CardId.Ghost) && (Hand(CardId.Shadow) || Hand(CardId.Voivode) || Hand(CardId.Scarlet))))
                return false;
            List<ClientCard> bodies = Bot.GetFaceupMonsters().Where(c => c.HasRace(CardRace.Zombie)
                && c.IsCode(CardId.Sucker, CardId.Scarlet, CardId.Shadow, CardId.Retainer, CardId.Familiar, CardId.Ghost, CardId.UniZombie, CardId.Mezuki))
                .OrderByDescending(c => c.IsCode(CardId.Sucker)).ThenBy(c => c.Attack).Take(3).ToList();
            if (bodies.Count != 3 || !bodies[0].IsCode(CardId.Sucker))
                return false;
            AI.SelectMaterials(bodies, HintMsg.LinkMaterial);
            return true;
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // The core includes legal opposing Zombies only while Sucker's
            // continuous effect applies. Preserve the Level 6 made by Desire.
            var ordered = cards.Distinct().OrderBy(c => c.Controller == 1 ? 0 : c.Level == 6 ? 4 :
                c.IsCode(CardId.Familiar, CardId.Retainer) ? 1 : Expendable(c) ? 2 : 3)
                .ThenBy(c => c.Controller == 1 ? (c.IsFaceup() ? -c.Attack : 0) : c.Attack).ToList();
            return AI.FindTributeSelection(ordered, min, max);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null)
            {
                int choice = -1;
                if (link.IsActivateCode(CardId.Desire))
                    choice = options.IndexOf(Util.GetStringId(CardId.Desire, WantLevel() ? 0 : 1));
                if (link.IsActivateCode(CardId.Bloom))
                    choice = options.IndexOf(1152); // Special Summon instead of adding to hand.
                if (link.IsActivateCode(CardId.Doomking))
                {
                    bool friendly = Duel.SolvingChainIndex >= 2
                        && Duel.CurrentChainInfo[Duel.SolvingChainIndex - 2].ActivatePlayer == 0;
                    int negate = options.IndexOf(Util.GetStringId(CardId.Doomking, 1));
                    int banish = options.IndexOf(Util.GetStringId(CardId.Doomking, 2));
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
            if (WorldActive() && Field(CardId.Sucker) && !Hand(CardId.Voivode))
                return CardId.Voivode;
            if (CanPrepareSucker() && !_familiarRevived && Grave(CardId.Familiar))
                return Bot.HasInDeck(CardId.Scarlet) ? CardId.Scarlet : CardId.Grace;
            return Field(CardId.Familiar) || Hand(CardId.Grace) || !Live(CardId.Scarlet) || Bot.LifePoints <= 3500 ? CardId.Shadow : CardId.Grace;
        }

        private int FamiliarSearch()
        {
            if (WorldActive() && (Field(CardId.Sucker) || CanPrepareSucker() && Field(CardId.Familiar)))
                return CardId.Voivode;
            if (!_ghostSummonUsed && Grave(CardId.Ghost))
                return !Hand(CardId.Shadow) ? CardId.Shadow : CardId.Voivode;
            if (!Field(CardId.Ghost) && !Hand(CardId.Ghost) && !Grave(CardId.Ghost))
                return CardId.Ghost;
            return !Hand(CardId.Shadow) ? CardId.Shadow : CardId.Fraulein;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.Ghost)
            {
                if (hint == HintMsg.Summon)
                    return Prefer(cards, min, max, EnemyTributes() >= 2 ? CardId.Voivode : CardId.Shadow, CardId.Scarlet, CardId.Voivode, CardId.Ghost);
                if (hint == HintMsg.AddToHand)
                    return Prefer(cards, min, max, GhostSearch(), CardId.Shadow, CardId.Scarlet, CardId.Voivode, CardId.Fraulein);
                if (hint == HintMsg.ToGrave)
                {
                    if (cards.All(c => c.Location == CardLocation.Deck))
                        return Prefer(cards, min, max, _retainerRevived ? CardId.Familiar : CardId.Retainer, CardId.Familiar);
                    if (CanPrepareSucker() && !_familiarRevived && Hand(CardId.Familiar))
                        return Prefer(cards, min, max, CardId.Familiar, CardId.Retainer, CardId.Grace, CardId.Ghost);
                    return Prefer(cards, min, max, CardId.Retainer, CardId.Grace, CardId.Ghost, CardId.Familiar, CardId.Domain, CardId.Fraulein, CardId.Scarlet, CardId.Voivode, CardId.Shadow, CardId.Domination, CardId.Desire);
                }
            }
            if (source == CardId.Familiar || source == CardId.Retainer)
            {
                if (hint == HintMsg.ToGrave)
                {
                    if (source == CardId.Retainer)
                        return Prefer(cards, min, max, CardId.Grace, CardId.Ghost, CardId.Domain, CardId.Familiar, CardId.Fraulein, CardId.Scarlet, CardId.Domination);
                    if (CanPrepareSucker())
                        return Prefer(cards, min, max, CardId.Scarlet, CardId.Grace, CardId.Retainer, CardId.Domain, CardId.Ghost);
                    return Prefer(cards, min, max, Field(CardId.Ghost) ? CardId.Ghost : CardId.Domain, CardId.Grace, CardId.Retainer, CardId.Ghost, CardId.Fraulein, CardId.Domination);
                }
                if (hint == HintMsg.AddToHand)
                {
                    if (source == CardId.Familiar)
                        return Prefer(cards, min, max, FamiliarSearch(), CardId.Shadow, CardId.Voivode, CardId.Scarlet, CardId.Ghost, CardId.Fraulein);
                    int spell = !Hand(CardId.Desire) && (Field(CardId.Ghost) || Field(CardId.Familiar)) ? CardId.Desire
                        : !Field(CardId.Domain) && !Hand(CardId.Domain) && Hand(CardId.Ghost) ? CardId.Domain : CardId.Domination;
                    return Prefer(cards, min, max, spell, CardId.Domination, CardId.Desire, CardId.Domain);
                }
            }
            if (source == CardId.Desire)
            {
                if (hint == HintMsg.Faceup)
                    return Prefer(cards, min, max, CardId.Ghost, CardId.Familiar, CardId.UniZombie, CardId.Retainer);
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, CardId.Scarlet, CardId.Voivode, CardId.Sucker, CardId.Grace, CardId.Familiar, CardId.Retainer);
                if (hint == HintMsg.ToGrave && cards.All(c => c.Location == CardLocation.Deck))
                {
                    int mill = Field(CardId.Ghost) && !_familiarRevived ? CardId.Familiar : Field(CardId.Familiar) ? CardId.Grace : CardId.Retainer;
                    return Prefer(cards, min, max, mill, CardId.Retainer, CardId.Grace, CardId.Familiar, CardId.Ghost);
                }
                if (hint == HintMsg.ToGrave)
                    return Prefer(cards, min, max, CardId.Ghost, CardId.Linkuriboh, CardId.Retainer, CardId.Familiar, CardId.UniZombie);
            }
            if (source == CardId.Linkuriboh && hint == HintMsg.Release)
                return Prefer(cards, min, max, CardId.Bloom);
            if (source == CardId.Sucker && hint == HintMsg.SpSummon && min <= 1 && max >= 1 && cards.Count > 0)
                return cards.OrderBy(c => c.Defense).ThenBy(c => c.Attack).Take(1).ToList();
            if (source == CardId.Shadow)
                return Prefer(cards, min, max, CardId.Scarlet, CardId.Grace, CardId.Voivode, CardId.Familiar, CardId.Retainer);
            if (source == CardId.Scarlet && cards.Any(c => c.Controller == 0))
                return Prefer(cards, min, max, CardId.Shadow, CardId.Voivode, CardId.Fraulein, CardId.Familiar, CardId.Retainer, CardId.Ghost, CardId.Grace);
            if (source == CardId.Mezuki)
                return Prefer(cards, min, max, CardId.Scarlet, CardId.Doomking, CardId.Voivode, CardId.Sucker, CardId.Grace, CardId.Shadow, CardId.UniZombie, CardId.Familiar);
            if (source == CardId.Bloom)
                return Prefer(cards, min, max, WorldActive() ? CardId.Doomking : CardId.Shadow, CardId.Scarlet, CardId.Voivode, CardId.Fraulein, CardId.Grace);
            if (source == CardId.OneForOne)
            {
                if (hint == HintMsg.ToGrave)
                    return Prefer(cards, min, max, CardId.Banshee, CardId.Grace, CardId.Mezuki, CardId.Doomking, CardId.Bloom, CardId.Retainer, CardId.Familiar, CardId.Scarlet);
                return Prefer(cards, min, max, WorldActive() ? CardId.Bloom : CardId.Familiar, CardId.Familiar, CardId.Bloom);
            }
            if (source == CardId.UniZombie)
            {
                if (hint == HintMsg.Faceup)
                    return Prefer(cards, min, max, CardId.UniZombie);
                if (cards.All(c => c.Location == CardLocation.Hand))
                    return Prefer(cards, min, max, CardId.Banshee, CardId.Mezuki, CardId.Doomking, CardId.Bloom, CardId.Grace, CardId.Retainer, CardId.Familiar);
            }
            if ((source == CardId.Burial || source == CardId.Beatrice || source == CardId.UniZombie)
                && cards.All(c => c.Location == CardLocation.Deck))
                return Prefer(cards, min, max, MillTarget(), CardId.Banshee, CardId.Bloom, CardId.Mezuki, CardId.Ghost, CardId.Retainer, CardId.Familiar);
            if (source == CardId.Voivode && hint == HintMsg.Release)
                return Prefer(cards, min, max, CardId.Retainer, CardId.Familiar, CardId.Ghost, CardId.Linkuriboh);
            if (source == CardId.Voivode && hint == HintMsg.SpSummon && max > 0)
            {
                var revivals = cards.Where(c => c.Controller == 1 && c.Location == CardLocation.Grave)
                    .Distinct().OrderByDescending(c => c.Level > 0).ThenByDescending(c => c.Attack).Take(max).ToList();
                return revivals.Count >= Math.Max(1, min) ? revivals : null;
            }
            if (source == CardId.ZombieVampire && hint == HintMsg.SpSummon && min <= 1 && max > 0 && cards.Count > 0)
                return cards.OrderByDescending(c => c.IsCode(CardId.Doomking, CardId.Scarlet)).ThenByDescending(c => c.Attack).Take(1).ToList();
            if (source == CardId.Sheridan || source == CardId.YukiOnna || source == CardId.Doomking || source == CardId.Fraulein || source == CardId.Scarlet)
                return Threat(cards, min, max);
            return null;
        }
    }
}
