using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // Re-evaluate the next step from public zones after each response. No future
    // summon, successful search or revival is assumed when accepting an offer.
    [Deck("Ogdoadic", "AI_Ogdoadic", "Normal")]
    public class OgdoadicExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Nunu = 36010310; // Nunu, the Ogdoadic Remnant
            public const int Nauya = 62405028; // Nauya, the Ogdoadic Remnant
            public const int Zohah = 35998832; // Zohah, the Ogdoadic Boundless
            public const int Keurse = 62383431; // Keurse, the Ogdoadic Light
            public const int Aron = 34172284; // Aron, the Ogdoadic King
            public const int NightSword = 20295753; // Night Sword Serpent
            public const int Habakiri = 13332685; // Ame no Habakiri no Mitsurugi
            public const int Murakumo = 19899073; // Ame no Murakumo no Mitsurugi
            public const int Futsu = 55397172; // Futsu no Mitama no Mitsurugi
            public const int Aramasa = 40543231; // Mitsurugi no Mikoto, Aramasa
            public const int Saji = 18176525; // Mitsurugi no Mikoto, Saji
            public const int Kusanagi = 82782870; // Mitsurugi no Mikoto, Kusanagi
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int SnakeRain = 17189677; // Snake Rain
            public const int Lily = 24050692; // Ogdoadic Water Lily
            public const int Daybreak = 78789356; // Ogdoadic Daybreak
            public const int Prayers = 45171524; // Mitsurugi Prayers
            public const int Ritual = 81560239; // Mitsurugi Ritual
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int Purification = 17954937; // Mitsurugi Great Purification

            // Extra Deck
            public const int King = 11398059; // King of the Feral Imps
            public const int Spider = 98978921; // Link Spider
            public const int Lizardose = 9763474; // Haggard Lizardose
            public const int Unicorn = 38342335; // Knightmare Unicorn
            public const int Bao = 4731783; // A Bao A Qu, the Lightless Shadow
            public const int Masquerena = 65741786; // I:P Masquerena
            public const int Echidna = 8602351; // Reptilianne Echidna
            public const int Knight = 29301450; // S:P Little Knight

            // Other card references
            public const int Token = 78789357; // Ogdoadic Token
            public const int PrimalToken = 27204312; // Primal Being Token
        }

        private int _pending;
        private CardLocation _pendingLocation;
        private bool _normalUsed, _habakiriUsed, _prayersTribute;
        private readonly Dictionary<int, CardLocation> _attempts = new Dictionary<int, CardLocation>();

        public OgdoadicExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            // Reserve the trap's grave effect until a useful revival and tribute coexist.
            Offer(CardId.Purification, UsePurification);
            Offer(CardId.Murakumo, UseMurakumo);
            Offer(CardId.Futsu, () => Card.Location == CardLocation.MonsterZone || CanSearch());
            Offer(CardId.Aron, () => Card.Location == CardLocation.MonsterZone &&
                (ActivateDescription != Util.GetStringId(CardId.Aron, 2) || CanSearch() || Bot.Graveyard.Count > 0));
            Offer(CardId.Knight, UseKnight);
            Offer(CardId.Masquerena, () => Duel.Player == 1 && EnemyBoard()
                && (Bot.HasInExtra(CardId.Knight) && Bot.GetFaceupMonsters().Any(c => c != Card && c.HasType(CardType.Effect))
                    || Bot.HasInExtra(CardId.Unicorn) && Bot.Hand.Count > 0 && Bot.GetMonsterCount() >= 2));
            Offer(CardId.Unicorn, () => EnemyBoard() && Bot.Hand.Count > 0);
            Offer(CardId.Bao, UseBao);

            // Put recycling and the two independent tribute searches before Night Sword.
            Offer(CardId.Kusanagi, () => ActivateDescription == 96 || Bot.Graveyard.Count + Bot.Banished.Count > 0);
            Offer(CardId.Habakiri, () => Card.Location != CardLocation.Hand && CanSearch());
            Offer(CardId.Saji, () => ActivateDescription == 96 || CanSearch());
            Offer(CardId.Aramasa, () => ActivateDescription == 96 || CanSearch());
            Offer(CardId.Keurse, () => Card.Location == CardLocation.MonsterZone);
            Offer(CardId.Nauya, () => Card.Location == CardLocation.MonsterZone && CanSearch());
            Offer(CardId.NightSword, () => !LimitSummons());
            Offer(CardId.King, CanSearch);
            Offer(CardId.Echidna, () => ActivateDescription == Util.GetStringId(CardId.Echidna, 1)
                ? CanSearch() && Enemy.GetFaceupMonsters().Any(c => c.Attack == 0)
                : Enemy.GetFaceupMonsters().Any(c => c.Attack > 0) || CanSearch());
            Offer(CardId.Lizardose, () => DefaultCheckWhetherBotCanDraw() && Bot.Deck.Count > 1
                && Bot.Graveyard.Any(c => c.IsCode(CardId.Nunu, CardId.Zohah, CardId.NightSword, CardId.Nauya, CardId.Saji, CardId.Aramasa, CardId.Kusanagi, CardId.Keurse)));

            // Lead with Nunu. Even if the send is negated, Nunu itself is in the GY.
            Offer(CardId.Nunu, () => Card.Location == CardLocation.Hand && CanMill() && !LimitSummons()
                && Bot.HasInDeck(CardId.Zohah, CardId.Nauya, CardId.Aramasa));
            Offer(CardId.SnakeRain, () => CanMill() && !LimitSummons() && Bot.Hand.Any(c => c != Card)
                && (!Grave(CardId.Keurse) || !Grave(CardId.Nauya)) && !Field(CardId.Keurse) && !Field(CardId.Futsu));
            Offer(CardId.Nauya, MillLight);
            Offer(CardId.Zohah, UseZohah);
            Offer(CardId.Nunu, () => Card.Location == CardLocation.Grave && !LimitSummons()
                && (LevelFours() == 1 || CanNormalFour() || Grave(CardId.Keurse) || Hand(CardId.Daybreak)));
            AddExecutor(ExecutorType.SpSummon, CardId.King, () => CanSearch() && !LimitSummons()
                && Pair(4, CardId.Nunu, CardId.NightSword, CardId.Zohah, CardId.Nauya, CardId.Saji, CardId.Aramasa, CardId.Kusanagi));
            Offer(CardId.Keurse, ReviveKeurse);
            Offer(CardId.Daybreak, UseTokens);
            AddExecutor(ExecutorType.SpSummon, CardId.Spider, () => !Field(CardId.Spider) && Tokens() >= 2 && !Field(CardId.Lizardose)
                && !Field(CardId.Unicorn) && Link(1, CardId.Spider, CardId.Token));
            AddExecutor(ExecutorType.SpSummon, CardId.Lizardose, () => Link(2, CardId.Lizardose, CardId.Spider, CardId.Token));
            AddExecutor(ExecutorType.SpSummon, CardId.Unicorn, () => Link(3, CardId.Unicorn, CardId.Lizardose, CardId.Token));
            AddExecutor(ExecutorType.SpSummon, CardId.Bao, () => Link(4, CardId.Bao, CardId.Unicorn, CardId.Token)
                || Tokens() == 0 && Link(4, CardId.Bao, CardId.Unicorn, CardId.King));
            Offer(CardId.Daybreak, () => Card.Location == CardLocation.Grave && CanMill()
                && (NeedSerpent() || Field(CardId.Futsu) || Field(CardId.Murakumo)));
            AddExecutor(ExecutorType.SpSummon, CardId.Echidna, MakeEchidna);

            // A lone Nauya gets Water Lily instead of spending its hand effect.
            AddExecutor(ExecutorType.Summon, CardId.Nauya, () => !Used(CardId.Nauya, CardLocation.MonsterZone) || LevelFours() == 1);
            AddExecutor(ExecutorType.Summon, CardId.Zohah, () => LevelFours() == 1 || Grave(CardId.Keurse) || Hand(CardId.Lily));
            Offer(CardId.Lily, () => CanMill() && !LimitSummons());
            // A drawn Saji cannot be summoned by Habakiri. Secure Prayers first.
            AddExecutor(ExecutorType.Summon, CardId.Saji, () => Hand(CardId.Habakiri) && !Hand(CardId.Prayers)
                && !_habakiriUsed && !Bot.HasInDeck(CardId.Saji) && Searchable(CardId.Prayers));
            Offer(CardId.Habakiri, () => Card.Location == CardLocation.Hand && !_habakiriUsed
                && Bot.HasInDeck(CardId.Saji, CardId.Aramasa, CardId.Kusanagi));
            Offer(CardId.Prayers, UsePrayers);
            // Leave room for both ritual monsters to return after Aron's tribute.
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, () => Field(CardId.Murakumo)
                && Bot.GetMonstersInMainZone().Count >= 4 && (Hand(CardId.Aron) || Grave(CardId.Aron)) && MakeMasquerena());
            Offer(CardId.Ritual, () => !LimitSummons() || !Field(CardId.Murakumo));
            Offer(CardId.Aron, ReviveAron);
            AddExecutor(ExecutorType.Summon, CardId.Aramasa, () => CanSearch() || LevelFours() == 1);
            AddExecutor(ExecutorType.Summon, CardId.Saji, () => CanSearch() || LevelFours() == 1);
            AddExecutor(ExecutorType.Summon, CardId.Kusanagi, () => Grave(CardId.Ritual) || Grave(CardId.Prayers) || LevelFours() == 1 || Grave(CardId.Keurse));
            AddExecutor(ExecutorType.Summon, CardId.NightSword, NormalExtender);
            AddExecutor(ExecutorType.Summon, CardId.Nunu, NormalExtender);
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, MakeMasquerena);
            AddExecutor(ExecutorType.SpSummon, CardId.Knight, BreakBoard);
            FinishRoutes();
        }

        // Capture only accepted actions, for costs that can arrive before MSG_CHAINING.
        private void Offer(int id, Func<bool> useful)
        {
            AddExecutor(ExecutorType.Activate, id, () =>
            {
                if (!Ready() || !useful()) return false;
                // The Mikoto destruction replacements don't start a chain.
                if (ActivateDescription == 96 && Card.IsCode(CardId.Saji, CardId.Kusanagi, CardId.Aramasa)) return true;
                _pending = id;
                _pendingLocation = Card.Location;
                return true;
            });
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player == 0 && card != null)
            {
                CardLocation origin = _pending == card.Id ? _pendingLocation : card.Location;
                if (card.IsCode(CardId.Habakiri) && origin == CardLocation.Hand) _habakiriUsed = true;
                CardLocation prior;
                _attempts.TryGetValue(card.Id, out prior);
                _attempts[card.Id] = prior | origin;
            }
            _pending = 0;
        }

        private bool Used(int id, CardLocation origin)
        {
            CardLocation attempts;
            return _attempts.TryGetValue(id, out attempts) && (attempts & origin) != 0;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0) _normalUsed = true;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            _pending = 0;
            _prayersTribute = false;
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            _pending = 0;
            _prayersTribute = false;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _pending = 0;
            _normalUsed = false;
            _prayersTribute = false;
            _attempts.Clear();
            if (Duel.Turn <= 1) _habakiriUsed = false;
        }

        private bool CanSearch() { return DefaultCheckWhetherBotCanSearch(); }
        private bool CanMill() { return !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck); }
        private bool LimitSummons() { return Duel.Player == 0 && enemyResolvedEffectIdList.Contains(_CardId.MaxxC); }
        private int Tokens() { return Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.Token)); }
        private int LevelFours() { return Bot.GetFaceupMonsters().Count(c => c.Level == 4 && !c.HasType(CardType.Token)); }
        private bool CanNormalFour()
        {
            return !_normalUsed && Bot.Hand.Any(c => c.IsCode(CardId.Zohah, CardId.Nauya, CardId.Aramasa, CardId.Saji, CardId.Kusanagi, CardId.NightSword, CardId.Nunu));
        }

        private bool NormalExtender()
        {
            return LevelFours() == 1 || Grave(CardId.Keurse) && Grave(CardId.Nauya) || Hand(CardId.Lily);
        }

        private bool MillLight()
        {
            if (Card.Location != CardLocation.Hand || !CanMill() || LimitSummons()) return false;
            bool tribute = Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.King, CardId.Token, CardId.Zohah, CardId.Saji, CardId.NightSword, CardId.Aramasa))
                || Grave(CardId.Nunu) || !_normalUsed && Bot.Hand.Any(c => c != Card && c.IsCode(CardId.Saji, CardId.Zohah, CardId.Aramasa, CardId.NightSword, CardId.Kusanagi));
            return tribute && !Grave(CardId.Nauya) && (Grave(CardId.Keurse) || Bot.HasInDeck(CardId.Keurse));
        }

        private bool UseZohah()
        {
            if (ActivateDescription == Util.GetStringId(CardId.Zohah, 0) || Card.Location == CardLocation.MonsterZone)
                return CanSearch() && (Field(CardId.Aron) || !Hand(CardId.Nauya) && !Grave(CardId.Nauya));
            return Card.Location == CardLocation.Grave && !_normalUsed && !LimitSummons()
                && Bot.Hand.Any(c => DiscardCost(c) < 5 || c.IsCode(CardId.Murakumo, CardId.Futsu))
                && (!CanNormalFour() || Hand(CardId.Keurse)) && (Grave(CardId.Nunu) || LevelFours() == 1 || Grave(CardId.Keurse));
        }

        private bool ReviveKeurse()
        {
            return Card.Location == CardLocation.Grave && !LimitSummons()
                && (Grave(CardId.Nauya) || Hand(CardId.Daybreak) || Grave(CardId.Zohah))
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.King, CardId.Saji, CardId.Aramasa, CardId.Token, CardId.Nunu, CardId.Zohah, CardId.NightSword, CardId.Kusanagi));
        }

        private bool UseTokens()
        {
            // Chain to Nibiru while Keurse can still be tributed, preserving the GY send.
            bool nibiru = Respond() && Duel.GetCurrentChainCard().IsCode(_CardId.NibiruThePrimalBeing);
            return Card.Location != CardLocation.Grave && Duel.Player == 0 && (Duel.CurrentChain.Count == 0 || nibiru)
                && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && !LimitSummons() && (Field(CardId.Keurse) || Field(CardId.Aron) && !Field(CardId.Futsu)
                    || Field(CardId.Murakumo) && !Used(CardId.Murakumo, CardLocation.Grave) && !Hand(CardId.Ritual) && CanSearch());
        }

        private bool NeedSerpent()
        {
            return LevelFours() == 1 && Field(CardId.Unicorn) && Tokens() == 0
                || !Hand(CardId.Habakiri) && !_habakiriUsed && (LevelFours() == 1 || Field(CardId.PrimalToken));
        }

        private bool MakeEchidna()
        {
            // Searching locks the Extra Deck to Reptiles. Use this bridge only
            // after losing the field or a King search, outside the token ladder.
            if (Field(CardId.Echidna) || _habakiriUsed || Hand(CardId.Habakiri) || !Searchable(CardId.Habakiri)
                || LimitSummons() || Enemy.GetFaceupMonsters().Count == 0 || Tokens() > 0) return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.IsCode(CardId.PrimalToken, CardId.NightSword, CardId.Nunu, CardId.Nauya, CardId.Zohah, CardId.Saji, CardId.Aramasa, CardId.Kusanagi, CardId.King))
                .FirstOrDefault(g => g.Any(c => c.HasRace(CardRace.Reptile)) && g.Any(c => c.IsCode(CardId.PrimalToken, CardId.King)));
            if (group == null) return false;
            AI.SelectMaterials(group, HintMsg.LinkMaterial);
            return true;
        }

        private bool UsePrayers()
        {
            if (Duel.Player == 1)
                return Enemy.GetMonsterCount() > 0 && (CanReviveRitual()
                    || Field(CardId.Murakumo) && CanSearch() && !Used(CardId.Murakumo, CardLocation.Grave));
            if (Duel.CurrentChain.Count != 0 || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                return false;
            if (Hand(CardId.Habakiri) && !_habakiriUsed) return false;
            return CanSearch() && Bot.HasInDeck(CardId.Habakiri, CardId.Murakumo, CardId.Aramasa, CardId.Saji, CardId.Futsu, CardId.Kusanagi)
                && (!_habakiriUsed || Hand(CardId.Habakiri) || !Field(CardId.Murakumo)) || CanReviveRitual();
        }

        private bool CanReviveRitual()
        {
            return Bot.LifePoints > 800 && !LimitSummons() && Bot.GetMonstersInMainZone().Count < 5
                && UsefulRitualInGrave();
        }

        private bool UsefulRitualInGrave()
        {
            return Bot.Graveyard.Any(c => c.IsCanRevive() && (c.IsCode(CardId.Futsu)
                || c.IsCode(CardId.Murakumo) && Enemy.GetMonsterCount() > 0));
        }

        private bool UsePurification()
        {
            if (Card.Location != CardLocation.Grave) return Respond();
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.King, CardId.Token, CardId.Saji, CardId.Aramasa, CardId.Zohah, CardId.NightSword))
                && (UsefulRitualInGrave() || Grave(CardId.Aron) && Duel.Player == 1);
        }

        private bool UseMurakumo()
        {
            if (Card.Location != CardLocation.MonsterZone) return CanSearch();
            if (ActivateDescription == Util.GetStringId(CardId.Murakumo, 1)) return Respond();
            return Enemy.GetMonsterCount() > 0 || ActivateDescription == -1 && Respond();
        }

        private bool ReviveAron()
        {
            if (Card.Location != CardLocation.Grave || LimitSummons()) return false;
            int reusable = Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.Murakumo, CardId.Futsu)
                && !Used(c.Id, CardLocation.Grave) && CanSearch());
            int spare = Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.King, CardId.Token, CardId.Saji, CardId.Kusanagi, CardId.Aramasa, CardId.Zohah, CardId.NightSword));
            return reusable + spare >= 2 && (reusable > 0 || !Field(CardId.Murakumo) && !Field(CardId.Futsu));
        }

        private bool UseKnight()
        {
            if (ActivateDescription == Util.GetStringId(CardId.Knight, 1) || ActivateDescription == -1 && Respond())
                return Respond() && Enemy.GetFaceupMonsters().Count > 0;
            return Enemy.GetMonsterCount() > 0 || (Duel.Player == 1 || Duel.Phase == DuelPhase.Main2)
                && (Enemy.GetSpellCount() > 0 || Enemy.Graveyard.Count > 0);
        }

        private bool NeedsLevelFour()
        {
            return LevelFours() == 1 && Bot.HasInExtra(CardId.King) && CanSearch()
                && Bot.Graveyard.Any(c => c.IsCode(CardId.Nunu, CardId.Zohah, CardId.Nauya, CardId.Saji, CardId.Aramasa, CardId.Kusanagi));
        }

        private bool UseBao()
        {
            if (Duel.Phase == DuelPhase.Standby) return DefaultCheckWhetherBotCanDraw() && Bot.Deck.Count > 5;
            if (Bot.Hand.Count == 0) return false;
            return Duel.Player == 0 ? Duel.CurrentChain.Count == 0 && (NeedsLevelFour() || EnemyBoard() || UsefulRitualInGrave())
                : EnemyBoard() && (Respond() || Enemy.GetMonsterCount() > 0);
        }

        // The token ladder has exactly one useful material pair at each step.
        private bool Link(int rating, int result, params int[] ids)
        {
            if (LimitSummons() || Field(result)) return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), rating, ids.Length, ids.Length,
                c => c.IsCode(ids)).FirstOrDefault(g => ids.All(id => g.Any(c => c.IsCode(id))));
            if (group == null) return false;
            AI.SelectMaterials(group, HintMsg.LinkMaterial);
            return true;
        }

        private bool MakeMasquerena()
        {
            if (Field(CardId.Masquerena) || !Bot.HasInExtra(CardId.Knight) || LimitSummons()) return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.IsCode(CardId.King, CardId.Token, CardId.NightSword, CardId.Zohah, CardId.Nunu, CardId.Nauya, CardId.Saji, CardId.Kusanagi, CardId.Aramasa, CardId.Keurse, CardId.Aron))
                .Where(g => Bot.GetFaceupMonsters().Any(c => !g.Contains(c) && c.HasType(CardType.Effect)))
                .OrderBy(g => g.Sum(c => c.Attack)).FirstOrDefault();
            if (group == null) return false;
            AI.SelectMaterials(group, HintMsg.LinkMaterial);
            return true;
        }

        private bool BreakBoard()
        {
            if (Field(CardId.Knight) || !EnemyBoard() || LimitSummons()
                || Enemy.GetMonsterCount() == 0 && Duel.Phase != DuelPhase.Main2) return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.HasType(CardType.Effect) && c.IsCode(CardId.King, CardId.Saji, CardId.Aramasa, CardId.NightSword, CardId.Zohah, CardId.Nunu, CardId.Nauya, CardId.Lizardose))
                .FirstOrDefault(g => g.Any(c => c.IsCode(CardId.King, CardId.Lizardose)));
            if (group == null) return false;
            AI.SelectMaterials(group, HintMsg.LinkMaterial);
            return true;
        }

        // Explicit prompt ownership. During resolution RouteExecutor uses the immutable
        // link even if a later effect moved a card or changed its controller.
        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (_pending != 0 && Duel.GetCurrentSolvingChainInfo() == null && !AI.HaveSelectedCards())
                return SelectRoute(_pending, cards, min, max, hint, cancelable);
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0 || min > max || max == 0) return null;
            if (min == 0 && cancelable && (hint == HintMsg.Release || hint == HintMsg.LinkMaterial))
                return new List<ClientCard>();

            if ((source == CardId.SnakeRain || source == CardId.Zohah || source == CardId.Unicorn || source == CardId.Bao)
                && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Hand))
                return cards.Distinct().OrderBy(DiscardCost).Take(min).ToList();

            switch (source)
            {
                case CardId.Nunu:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, Grave(CardId.Zohah) || Hand(CardId.Zohah) ? CardId.Nauya : CardId.Zohah, CardId.Nauya, CardId.Zohah, CardId.Saji);
                    break;
                case CardId.Zohah:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Nauya, CardId.Nunu, CardId.Keurse, CardId.Aron);
                    break;
                case CardId.Nauya:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, Grave(CardId.Keurse) ? CardId.Nunu : CardId.Keurse, CardId.Nunu, CardId.Aron);
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, Field(CardId.Keurse) && !Hand(CardId.Daybreak) || Hand(CardId.Lily) ? CardId.Daybreak : CardId.Lily, CardId.Lily, CardId.Daybreak);
                    break;
                case CardId.SnakeRain:
                    if (hint == HintMsg.ToGrave) return SnakeRainTargets(cards, min, max);
                    break;
                case CardId.Lily:
                    if (hint == HintMsg.ToGrave)
                    {
                        // The newly sent name counts toward the five-name revival threshold.
                        if (Bot.Graveyard.Where(c => c.HasRace(CardRace.Reptile)).Select(c => c.CurrentCode).Distinct().Count() == 4)
                        {
                            IList<ClientCard> fifth = Prefer(cards.Where(c => !Grave(c.Id)).ToList(), min, max,
                                CardId.NightSword, CardId.Aramasa, CardId.Saji, CardId.Keurse, CardId.Aron, CardId.Nunu, CardId.Nauya, CardId.Zohah, CardId.Kusanagi);
                            if (fifth != null) return fifth;
                        }
                        if (Grave(CardId.Nauya) && !Grave(CardId.Keurse) && !Field(CardId.Keurse) && Bot.GetMonsterCount() > 0)
                            return Prefer(cards, min, max, CardId.Keurse, CardId.NightSword, CardId.Nunu);
                        if (!Grave(CardId.Nunu) && !Used(CardId.Nunu, CardLocation.Grave)
                            && (Bot.GetMonsterCount() == 0 || Field(CardId.Nauya) || Field(CardId.Keurse) || Field(CardId.Zohah)))
                            return Prefer(cards, min, max, CardId.Nunu, CardId.NightSword, CardId.Nauya);
                        return Prefer(cards, min, max, CardId.NightSword, CardId.Aramasa, CardId.Saji, CardId.Aron, CardId.Nauya);
                    }
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Murakumo, CardId.Futsu, !_habakiriUsed ? CardId.Aramasa : CardId.Saji,
                            CardId.Keurse, CardId.Nauya, CardId.Aron, CardId.Nunu, CardId.Zohah);
                    break;
                case CardId.King:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, KingSearch(), CardId.Aron, CardId.Aramasa, CardId.Nauya, CardId.Nunu, CardId.Habakiri);
                    if (cards.All(c => c.Location == CardLocation.Overlay))
                        return Prefer(cards, min, max, CardId.Nunu, CardId.NightSword, CardId.Zohah, CardId.Nauya);
                    break;
                case CardId.Keurse:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Nauya, CardId.Zohah, CardId.Nunu);
                    return Prefer(cards, min, max, CardId.King, CardId.Token, CardId.Saji, CardId.Aramasa, CardId.Nunu, CardId.NightSword, CardId.Zohah, CardId.Kusanagi);
                case CardId.Daybreak:
                    if (hint == HintMsg.ToDeck) return Prefer(cards, min, max, CardId.NightSword, CardId.Kusanagi, CardId.Nunu, CardId.Zohah, CardId.Saji, CardId.Nauya);
                    if (hint == HintMsg.ToGrave)
                    {
                        if (Field(CardId.Unicorn) && Field(CardId.Nauya) && !Used(CardId.Nunu, CardLocation.Grave))
                            return Prefer(cards, min, max, CardId.Nunu, CardId.NightSword, CardId.Aron);
                        return Prefer(cards, min, max, NeedSerpent() ? CardId.NightSword : CardId.Aron, CardId.Aron, CardId.NightSword, CardId.Nunu, CardId.Saji);
                    }
                    return Prefer(cards, min, max, CardId.Keurse, CardId.Aron, CardId.Murakumo, CardId.NightSword, CardId.Nunu);
                case CardId.Aron:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, _habakiriUsed ? CardId.Nauya : CardId.Habakiri, CardId.Nunu, CardId.Saji, CardId.Aramasa);
                    return Prefer(cards, min, max, !Used(CardId.Futsu, CardLocation.Grave) ? CardId.Futsu : CardId.Zohah,
                        !Used(CardId.Murakumo, CardLocation.Grave) ? CardId.Murakumo : CardId.Zohah, CardId.Zohah, CardId.Token, CardId.King, CardId.Saji, CardId.Aramasa, CardId.NightSword);
                case CardId.Echidna:
                    if (hint == HintMsg.Faceup) return Threat(cards, min, max);
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, CardId.Habakiri, CardId.Aron, CardId.Murakumo, CardId.Nauya, CardId.Aramasa, CardId.Saji);
                    break;
                case CardId.Lizardose:
                    if (hint == HintMsg.Remove)
                        return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(), min, max,
                            CardId.Nunu, CardId.Zohah, CardId.NightSword, CardId.Saji, CardId.Aramasa, CardId.Kusanagi, CardId.Nauya, CardId.Keurse);
                    if (hint == HintMsg.Target)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Token, CardId.Nauya, CardId.Lizardose);
                    break;
                case CardId.Unicorn:
                    if (hint == HintMsg.ToDeck) return Threat(cards, min, max);
                    break;
                case CardId.Bao:
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                    if (hint == HintMsg.SpSummon)
                    {
                        if (Duel.Player == 0 && NeedsLevelFour())
                            return Prefer(cards, min, max, CardId.Nunu, CardId.Zohah, CardId.Nauya, CardId.Aramasa, CardId.Saji, CardId.Kusanagi);
                        return Prefer(cards, min, max, CardId.Murakumo, CardId.Futsu, CardId.Aron, CardId.Keurse, CardId.Saji, CardId.Aramasa, CardId.Kusanagi);
                    }
                    break;
                case CardId.Masquerena:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Knight, CardId.Unicorn);
                    if (hint == HintMsg.LinkMaterial)
                        return Prefer(cards, min, max, CardId.Masquerena, CardId.King, CardId.Zohah, CardId.Saji, CardId.Aramasa, CardId.NightSword,
                            CardId.Nunu, CardId.Nauya, CardId.Keurse, CardId.Aron, CardId.Futsu, CardId.Murakumo, CardId.Bao);
                    break;
                case CardId.Knight:
                    if (hint == HintMsg.Remove)
                    {
                        if (min == 1 && cards.All(c => c.Controller == 0))
                        {
                            ClientCard threatened = cards.FirstOrDefault(c => Duel.ChainTargets.Contains(c));
                            if (threatened != null) return new[] { threatened };
                        }
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Knight, CardId.King, CardId.Aramasa, CardId.Saji);
                    }
                    break;
                case CardId.Habakiri:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Saji, CardId.Aramasa, CardId.Kusanagi);
                    if (hint == HintMsg.Release)
                        return Prefer(cards, min, max, CardId.Saji, CardId.Token, CardId.King, CardId.Aramasa, CardId.Kusanagi);
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !Hand(CardId.Ritual) ? CardId.Ritual : !Hand(CardId.Murakumo) ? CardId.Murakumo : CardId.Purification,
                            CardId.Prayers, CardId.Ritual, CardId.Purification, CardId.Futsu);
                    break;
                case CardId.Saji:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !Hand(CardId.Prayers) && !PrayersUsed() ? CardId.Prayers : !Hand(CardId.Ritual)
                            ? CardId.Ritual : CardId.Purification, CardId.Prayers, CardId.Ritual, CardId.Purification);
                    break;
                case CardId.Aramasa:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !_habakiriUsed && !Hand(CardId.Habakiri) ? CardId.Habakiri :
                            !Hand(CardId.Murakumo) && !Field(CardId.Murakumo) ? CardId.Murakumo : CardId.Futsu, CardId.Murakumo, CardId.Saji, CardId.Kusanagi);
                    break;
                case CardId.Kusanagi:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Ritual, CardId.Prayers, CardId.Purification, CardId.Murakumo, CardId.Futsu);
                    break;
                case CardId.Prayers:
                    if (hint == HintMsg.Release)
                    {
                        _prayersTribute = true;
                        return Prefer(cards, min, max, Duel.Player == 1 ? CardId.Murakumo : CardId.Habakiri, CardId.Keurse,
                            CardId.Aron, CardId.NightSword, CardId.Nunu, CardId.Zohah, CardId.Kusanagi, CardId.Token, CardId.Murakumo, CardId.Futsu, CardId.Aramasa, CardId.Saji);
                    }
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, PrayersSearch(), CardId.Murakumo, CardId.Aramasa, CardId.Saji, CardId.Futsu);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Murakumo, CardId.Futsu, CardId.Aramasa, CardId.Saji, CardId.Kusanagi);
                    break;
                case CardId.Ritual:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Field(CardId.Murakumo) || Grave(CardId.Murakumo) ? CardId.Futsu : CardId.Murakumo,
                            CardId.Murakumo, CardId.Futsu, CardId.Habakiri);
                    if (hint == HintMsg.Release)
                    {
                        // SelectSubGroup asks one material at a time. Only the hand-summon
                        // mode offers deck tributes. Kusanagi recovers the spell for mode two.
                        if (cards.Any(c => c.Location == CardLocation.Deck))
                        {
                            bool sajiLive = CanSearch() && !Used(CardId.Saji, CardLocation.MonsterZone | CardLocation.Grave);
                            return Prefer(cards, min, max, CardId.Kusanagi, sajiLive ? CardId.Saji : CardId.NightSword, CardId.NightSword,
                                CardId.Saji, CardId.Nunu, CardId.Aramasa, CardId.Nauya, CardId.Aron);
                        }
                        return Prefer(cards, min, max, CardId.Aron, CardId.Murakumo, CardId.Habakiri, CardId.Keurse, CardId.Futsu, CardId.Saji, CardId.Kusanagi, CardId.Aramasa, CardId.NightSword);
                    }
                    break;
                case CardId.Futsu:
                case CardId.Murakumo:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !Hand(CardId.Prayers) && !Bot.HasInSpellZone(CardId.Prayers) ? CardId.Prayers :
                            CardId.Purification, CardId.Purification, CardId.Ritual, CardId.Prayers, CardId.Saji);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Murakumo, CardId.Aron, CardId.Saji, CardId.Aramasa, CardId.Kusanagi, CardId.Keurse, CardId.Nauya);
                    break;
                case CardId.Purification:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Murakumo, CardId.Futsu, CardId.Aron, CardId.Keurse, CardId.Saji);
                    if (cards.All(c => c.Location == CardLocation.MonsterZone))
                        return Prefer(cards, min, max, CardId.Token, CardId.King, CardId.Saji, CardId.Aramasa, CardId.NightSword, CardId.Murakumo, CardId.Futsu, CardId.Habakiri, CardId.Keurse, CardId.Aron);
                    break;
            }
            return null;
        }

        private int KingSearch()
        {
            if (!Used(CardId.Nauya, CardLocation.MonsterZone) && !Used(CardId.Nauya, CardLocation.Hand)
                && !Hand(CardId.Nauya) && !Grave(CardId.Nauya) && !Grave(CardId.Keurse) && Bot.HasInDeck(CardId.Keurse) && Bot.HasInDeck(CardId.Nauya))
                return CardId.Nauya;
            if (!_habakiriUsed && !Hand(CardId.Habakiri)) return CardId.Habakiri;
            if (!_normalUsed && Grave(CardId.Ritual) && !Hand(CardId.Ritual) && !Hand(CardId.Kusanagi)
                && !Used(CardId.Kusanagi, CardLocation.Grave | CardLocation.MonsterZone) && Bot.HasInDeck(CardId.Kusanagi)) return CardId.Kusanagi;
            if (!Hand(CardId.Aron) && !Grave(CardId.Aron) && !Field(CardId.Aron)) return CardId.Aron;
            return !Hand(CardId.Murakumo) && !Field(CardId.Murakumo) ? CardId.Murakumo : CardId.Aramasa;
        }

        private bool PrayersUsed()
        {
            return Used(CardId.Prayers, CardLocation.Hand) || Used(CardId.Prayers, CardLocation.SpellZone);
        }

        private int PrayersSearch()
        {
            if (_prayersTribute && Field(CardId.Saji) && !_habakiriUsed && !Hand(CardId.Habakiri)) return CardId.Aramasa;
            if (!_habakiriUsed && !Hand(CardId.Habakiri)) return CardId.Habakiri;
            if (!LimitSummons() && Bot.LifePoints > 800 && !Hand(CardId.Aramasa) && !Field(CardId.Aramasa)
                && !Used(CardId.Aramasa, CardLocation.MonsterZone) && !Used(CardId.Aramasa, CardLocation.Grave)) return CardId.Aramasa;
            return Hand(CardId.Murakumo) || Field(CardId.Murakumo) ? CardId.Futsu : CardId.Murakumo;
        }

        private int DiscardCost(ClientCard card)
        {
            if (card.IsCode(CardId.Keurse, CardId.Aron)) return 0;
            if (Bot.Hand.Count(c => c.IsCode(card.Id)) > 1 || card.IsCode(CardId.Habakiri) && _habakiriUsed && !Hand(CardId.Prayers)) return 1;
            if (card.IsCode(CardId.NightSword, CardId.Purification, CardId.Zohah)) return 2;
            if (card.IsCode(CardId.Habakiri, CardId.Ritual, CardId.Prayers, CardId.Murakumo, CardId.Futsu)) return 5;
            if (card.IsCode(CardId.Nunu, CardId.Nauya, CardId.Lily, CardId.Daybreak, CardId.Aramasa, CardId.Saji, _CardId.CalledByTheGrave)) return 4;
            return 3;
        }

        private IList<ClientCard> SnakeRainTargets(IList<ClientCard> cards, int min, int max)
        {
            // The first push is Nunu + Zohah. Sending Nauya and Keurse together
            // leaves the second push available even if King is negated.
            int[] priority = { CardId.Nunu, CardId.Nauya, CardId.Keurse, !EnemyBoard() && !CanNormalFour() && !_normalUsed && Bot.Hand.Count > 0 ?
                CardId.Zohah : CardId.NightSword, CardId.NightSword, CardId.Zohah, CardId.Aron, CardId.Saji, CardId.Aramasa };
            List<ClientCard> own = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Deck).Distinct().ToList();
            if (own.Count < min || min > max) return null;
            var picks = new List<ClientCard>();
            foreach (int id in priority.Distinct())
            {
                if (Grave(id) || Field(id)) continue;
                ClientCard target = own.FirstOrDefault(c => c.IsCode(id));
                if (target != null) picks.Add(target);
            }
            return picks.Concat(own).Distinct().Take(min).ToList();
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Prayers, 1))
                return Hand(CardId.Habakiri) && _habakiriUsed || Duel.Player == 1 && Field(CardId.Murakumo) && CanSearch()
                    || Duel.Player == 0 && Field(CardId.Saji) && !_habakiriUsed && Bot.LifePoints > 800 && !LimitSummons()
                        && Searchable(CardId.Aramasa) && Bot.Hand.Any(c => c.IsCode(CardId.Keurse, CardId.Aron, CardId.NightSword, CardId.Nunu, CardId.Zohah, CardId.Kusanagi));
            // Without a tribute the search and revival are mutually exclusive.
            if (desc == Util.GetStringId(CardId.Prayers, 2))
                return Bot.LifePoints <= 800 || CanSearch() && (_prayersTribute || !CanReviveRitual());
            if (desc == Util.GetStringId(CardId.Prayers, 3) || desc == Util.GetStringId(CardId.Prayers, 4))
                return Bot.LifePoints > 800 && !LimitSummons() && (Hand(CardId.Aramasa) || Hand(CardId.Saji) || Hand(CardId.Kusanagi)
                    || Grave(CardId.Aramasa) || Grave(CardId.Saji) || Grave(CardId.Kusanagi) || Grave(CardId.Murakumo) || Grave(CardId.Futsu));
            if (desc == Util.GetStringId(CardId.Daybreak, 2)) return CanMill();
            if (desc == Util.GetStringId(CardId.Lily, 0) || desc == Util.GetStringId(CardId.Murakumo, 4)
                || desc == Util.GetStringId(CardId.Futsu, 2) || desc == Util.GetStringId(CardId.Habakiri, 3)) return !LimitSummons();
            if (desc == Util.GetStringId(CardId.Unicorn, 1)) return DefaultCheckWhetherBotCanDraw() && Bot.Deck.Count > 1;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (desc == 210 && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Daybreak))
                return !LimitSummons() && !Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 1
                    && c.IsActivateCode(_CardId.NibiruThePrimalBeing));
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int ritual = Util.GetStringId(CardId.Ritual, Field(CardId.Murakumo) && Bot.HasInDeck(CardId.Futsu) ? 1 : 2);
            if (options.Contains(ritual)) return options.IndexOf(ritual);
            bool revive = Duel.Player == 0 && NeedsLevelFour() || UsefulRitualInGrave()
                && (Enemy.GetMonsterCount() >= 2 || !EnemyBoard());
            int bao = Util.GetStringId(CardId.Bao, revive ? 3 : 2);
            if (options.Contains(bao)) return options.IndexOf(bao);
            return base.OnSelectOption(options);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            // Keep the Extra Monster Zone free for the Spider -> Lizardose ladder.
            if (cardId == CardId.King && player == 0 && location == CardLocation.MonsterZone)
            {
                foreach (int zone in new[] { 4, 1, 16, 2, 8 })
                    if ((available & zone) != 0) return zone;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }
    }
}
