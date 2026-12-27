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
        private const int Nunu = 36010310, Nauya = 62405028, Zohah = 35998832, Keurse = 62383431;
        private const int Aron = 34172284, NightSword = 20295753, SnakeRain = 17189677;
        private const int Lily = 24050692, Daybreak = 78789356, Token = 78789357;
        private const int Habakiri = 13332685, Murakumo = 19899073, Futsu = 55397172;
        private const int Saji = 18176525, Aramasa = 40543231, Kusanagi = 82782870;
        private const int Prayers = 45171524, Ritual = 81560239, Purification = 17954937;
        private const int King = 11398059, Spider = 98978921, Lizardose = 9763474;
        private const int Unicorn = 38342335, Bao = 4731783, Masquerena = 65741786, Knight = 29301450;
        private const int Echidna = 8602351, PrimalToken = 27204312;

        private int _pending;
        private CardLocation _pendingLocation;
        private bool _normalUsed, _habakiriUsed, _prayersTribute;
        private readonly Dictionary<int, CardLocation> _attempts = new Dictionary<int, CardLocation>();

        public OgdoadicExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            // Reserve the trap's grave effect until a useful revival and tribute coexist.
            Offer(Purification, UsePurification);
            Offer(Murakumo, UseMurakumo);
            Offer(Futsu, () => Card.Location == CardLocation.MonsterZone || CanSearch());
            Offer(Aron, () => Card.Location == CardLocation.MonsterZone &&
                (ActivateDescription != Util.GetStringId(Aron, 2) || CanSearch() || Bot.Graveyard.Count > 0));
            Offer(Knight, UseKnight);
            Offer(Masquerena, () => Duel.Player == 1 && EnemyBoard()
                && (Bot.HasInExtra(Knight) && Bot.GetFaceupMonsters().Any(c => c != Card && c.HasType(CardType.Effect))
                    || Bot.HasInExtra(Unicorn) && Bot.Hand.Count > 0 && Bot.GetMonsterCount() >= 2));
            Offer(Unicorn, () => EnemyBoard() && Bot.Hand.Count > 0);
            Offer(Bao, UseBao);

            // Put recycling and the two independent tribute searches before Night Sword.
            Offer(Kusanagi, () => ActivateDescription == 96 || Bot.Graveyard.Count + Bot.Banished.Count > 0);
            Offer(Habakiri, () => Card.Location != CardLocation.Hand && CanSearch());
            Offer(Saji, () => ActivateDescription == 96 || CanSearch());
            Offer(Aramasa, () => ActivateDescription == 96 || CanSearch());
            Offer(Keurse, () => Card.Location == CardLocation.MonsterZone);
            Offer(Nauya, () => Card.Location == CardLocation.MonsterZone && CanSearch());
            Offer(NightSword, () => !LimitSummons());
            Offer(King, CanSearch);
            Offer(Echidna, () => ActivateDescription == Util.GetStringId(Echidna, 1)
                ? CanSearch() && Enemy.GetFaceupMonsters().Any(c => c.Attack == 0)
                : Enemy.GetFaceupMonsters().Any(c => c.Attack > 0) || CanSearch());
            Offer(Lizardose, () => DefaultCheckWhetherBotCanDraw() && Bot.Deck.Count > 1
                && Bot.Graveyard.Any(c => c.IsCode(Nunu, Zohah, NightSword, Nauya, Saji, Aramasa, Kusanagi, Keurse)));

            // Lead with Nunu. Even if the send is negated, Nunu itself is in the GY.
            Offer(Nunu, () => Card.Location == CardLocation.Hand && CanMill() && !LimitSummons()
                && Bot.HasInDeck(Zohah, Nauya, Aramasa));
            Offer(SnakeRain, () => CanMill() && !LimitSummons() && Bot.Hand.Any(c => c != Card)
                && (!Grave(Keurse) || !Grave(Nauya)) && !Field(Keurse) && !Field(Futsu));
            Offer(Nauya, MillLight);
            Offer(Zohah, UseZohah);
            Offer(Nunu, () => Card.Location == CardLocation.Grave && !LimitSummons()
                && (LevelFours() == 1 || CanNormalFour() || Grave(Keurse) || Hand(Daybreak)));
            AddExecutor(ExecutorType.SpSummon, King, () => CanSearch() && !LimitSummons()
                && Pair(4, Nunu, NightSword, Zohah, Nauya, Saji, Aramasa, Kusanagi));
            Offer(Keurse, ReviveKeurse);
            Offer(Daybreak, UseTokens);
            AddExecutor(ExecutorType.SpSummon, Spider, () => !Field(Spider) && Tokens() >= 2 && !Field(Lizardose)
                && !Field(Unicorn) && Link(1, Spider, Token));
            AddExecutor(ExecutorType.SpSummon, Lizardose, () => Link(2, Lizardose, Spider, Token));
            AddExecutor(ExecutorType.SpSummon, Unicorn, () => Link(3, Unicorn, Lizardose, Token));
            AddExecutor(ExecutorType.SpSummon, Bao, () => Link(4, Bao, Unicorn, Token)
                || Tokens() == 0 && Link(4, Bao, Unicorn, King));
            Offer(Daybreak, () => Card.Location == CardLocation.Grave && CanMill()
                && (NeedSerpent() || Field(Futsu) || Field(Murakumo)));
            AddExecutor(ExecutorType.SpSummon, Echidna, MakeEchidna);

            // A lone Nauya gets Water Lily instead of spending its hand effect.
            AddExecutor(ExecutorType.Summon, Nauya, () => !Used(Nauya, CardLocation.MonsterZone) || LevelFours() == 1);
            AddExecutor(ExecutorType.Summon, Zohah, () => LevelFours() == 1 || Grave(Keurse) || Hand(Lily));
            Offer(Lily, () => CanMill() && !LimitSummons());
            // A drawn Saji cannot be summoned by Habakiri. Secure Prayers first.
            AddExecutor(ExecutorType.Summon, Saji, () => Hand(Habakiri) && !Hand(Prayers)
                && !_habakiriUsed && !Bot.HasInDeck(Saji) && Searchable(Prayers));
            Offer(Habakiri, () => Card.Location == CardLocation.Hand && !_habakiriUsed
                && Bot.HasInDeck(Saji, Aramasa, Kusanagi));
            Offer(Prayers, UsePrayers);
            // Leave room for both ritual monsters to return after Aron's tribute.
            AddExecutor(ExecutorType.SpSummon, Masquerena, () => Field(Murakumo)
                && Bot.GetMonstersInMainZone().Count >= 4 && (Hand(Aron) || Grave(Aron)) && MakeMasquerena());
            Offer(Ritual, () => !LimitSummons() || !Field(Murakumo));
            Offer(Aron, ReviveAron);
            AddExecutor(ExecutorType.Summon, Aramasa, () => CanSearch() || LevelFours() == 1);
            AddExecutor(ExecutorType.Summon, Saji, () => CanSearch() || LevelFours() == 1);
            AddExecutor(ExecutorType.Summon, Kusanagi, () => Grave(Ritual) || Grave(Prayers) || LevelFours() == 1 || Grave(Keurse));
            AddExecutor(ExecutorType.Summon, NightSword, NormalExtender);
            AddExecutor(ExecutorType.Summon, Nunu, NormalExtender);
            AddExecutor(ExecutorType.SpSummon, Masquerena, MakeMasquerena);
            AddExecutor(ExecutorType.SpSummon, Knight, BreakBoard);
            FinishRoutes();
        }

        // Capture only accepted actions, for costs that can arrive before MSG_CHAINING.
        private void Offer(int id, Func<bool> useful)
        {
            AddExecutor(ExecutorType.Activate, id, () =>
            {
                if (!Ready() || !useful()) return false;
                // The Mikoto destruction replacements don't start a chain.
                if (ActivateDescription == 96 && Card.IsCode(Saji, Kusanagi, Aramasa)) return true;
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
                if (card.IsCode(Habakiri) && origin == CardLocation.Hand) _habakiriUsed = true;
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
        private int Tokens() { return Bot.GetFaceupMonsters().Count(c => c.IsCode(Token)); }
        private int LevelFours() { return Bot.GetFaceupMonsters().Count(c => c.Level == 4 && !c.HasType(CardType.Token)); }
        private bool CanNormalFour()
        {
            return !_normalUsed && Bot.Hand.Any(c => c.IsCode(Zohah, Nauya, Aramasa, Saji, Kusanagi, NightSword, Nunu));
        }

        private bool NormalExtender()
        {
            return LevelFours() == 1 || Grave(Keurse) && Grave(Nauya) || Hand(Lily);
        }

        private bool MillLight()
        {
            if (Card.Location != CardLocation.Hand || !CanMill() || LimitSummons()) return false;
            bool tribute = Bot.GetFaceupMonsters().Any(c => c.IsCode(King, Token, Zohah, Saji, NightSword, Aramasa))
                || Grave(Nunu) || !_normalUsed && Bot.Hand.Any(c => c != Card && c.IsCode(Saji, Zohah, Aramasa, NightSword, Kusanagi));
            return tribute && !Grave(Nauya) && (Grave(Keurse) || Bot.HasInDeck(Keurse));
        }

        private bool UseZohah()
        {
            if (ActivateDescription == Util.GetStringId(Zohah, 0) || Card.Location == CardLocation.MonsterZone)
                return CanSearch() && (Field(Aron) || !Hand(Nauya) && !Grave(Nauya));
            return Card.Location == CardLocation.Grave && !_normalUsed && !LimitSummons()
                && Bot.Hand.Any(c => DiscardCost(c) < 5 || c.IsCode(Murakumo, Futsu))
                && (!CanNormalFour() || Hand(Keurse)) && (Grave(Nunu) || LevelFours() == 1 || Grave(Keurse));
        }

        private bool ReviveKeurse()
        {
            return Card.Location == CardLocation.Grave && !LimitSummons()
                && (Grave(Nauya) || Hand(Daybreak) || Grave(Zohah))
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(King, Saji, Aramasa, Token, Nunu, Zohah, NightSword, Kusanagi));
        }

        private bool UseTokens()
        {
            // Chain to Nibiru while Keurse can still be tributed, preserving the GY send.
            bool nibiru = Respond() && Duel.GetCurrentChainCard().IsCode(_CardId.NibiruThePrimalBeing);
            return Card.Location != CardLocation.Grave && Duel.Player == 0 && (Duel.CurrentChain.Count == 0 || nibiru)
                && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
                && !LimitSummons() && (Field(Keurse) || Field(Aron) && !Field(Futsu)
                    || Field(Murakumo) && !Used(Murakumo, CardLocation.Grave) && !Hand(Ritual) && CanSearch());
        }

        private bool NeedSerpent()
        {
            return LevelFours() == 1 && Field(Unicorn) && Tokens() == 0
                || !Hand(Habakiri) && !_habakiriUsed && (LevelFours() == 1 || Field(PrimalToken));
        }

        private bool MakeEchidna()
        {
            // Searching locks the Extra Deck to Reptiles. Use this bridge only
            // after losing the field or a King search, outside the token ladder.
            if (Field(Echidna) || _habakiriUsed || Hand(Habakiri) || !Searchable(Habakiri)
                || LimitSummons() || Enemy.GetFaceupMonsters().Count == 0 || Tokens() > 0) return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.IsCode(PrimalToken, NightSword, Nunu, Nauya, Zohah, Saji, Aramasa, Kusanagi, King))
                .FirstOrDefault(g => g.Any(c => c.HasRace(CardRace.Reptile)) && g.Any(c => c.IsCode(PrimalToken, King)));
            if (group == null) return false;
            AI.SelectMaterials(group, HintMsg.LinkMaterial);
            return true;
        }

        private bool UsePrayers()
        {
            if (Duel.Player == 1)
                return Enemy.GetMonsterCount() > 0 && (CanReviveRitual()
                    || Field(Murakumo) && CanSearch() && !Used(Murakumo, CardLocation.Grave));
            if (Duel.CurrentChain.Count != 0 || Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2)
                return false;
            if (Hand(Habakiri) && !_habakiriUsed) return false;
            return CanSearch() && Bot.HasInDeck(Habakiri, Murakumo, Aramasa, Saji, Futsu, Kusanagi)
                && (!_habakiriUsed || Hand(Habakiri) || !Field(Murakumo)) || CanReviveRitual();
        }

        private bool CanReviveRitual()
        {
            return Bot.LifePoints > 800 && !LimitSummons() && Bot.GetMonstersInMainZone().Count < 5
                && UsefulRitualInGrave();
        }

        private bool UsefulRitualInGrave()
        {
            return Bot.Graveyard.Any(c => c.IsCanRevive() && (c.IsCode(Futsu)
                || c.IsCode(Murakumo) && Enemy.GetMonsterCount() > 0));
        }

        private bool UsePurification()
        {
            if (Card.Location != CardLocation.Grave) return Respond();
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(King, Token, Saji, Aramasa, Zohah, NightSword))
                && (UsefulRitualInGrave() || Grave(Aron) && Duel.Player == 1);
        }

        private bool UseMurakumo()
        {
            if (Card.Location != CardLocation.MonsterZone) return CanSearch();
            if (ActivateDescription == Util.GetStringId(Murakumo, 1)) return Respond();
            return Enemy.GetMonsterCount() > 0 || ActivateDescription == -1 && Respond();
        }

        private bool ReviveAron()
        {
            if (Card.Location != CardLocation.Grave || LimitSummons()) return false;
            int reusable = Bot.GetFaceupMonsters().Count(c => c.IsCode(Murakumo, Futsu)
                && !Used(c.Id, CardLocation.Grave) && CanSearch());
            int spare = Bot.GetFaceupMonsters().Count(c => c.IsCode(King, Token, Saji, Kusanagi, Aramasa, Zohah, NightSword));
            return reusable + spare >= 2 && (reusable > 0 || !Field(Murakumo) && !Field(Futsu));
        }

        private bool UseKnight()
        {
            if (ActivateDescription == Util.GetStringId(Knight, 1) || ActivateDescription == -1 && Respond())
                return Respond() && Enemy.GetFaceupMonsters().Count > 0;
            return Enemy.GetMonsterCount() > 0 || (Duel.Player == 1 || Duel.Phase == DuelPhase.Main2)
                && (Enemy.GetSpellCount() > 0 || Enemy.Graveyard.Count > 0);
        }

        private bool NeedsLevelFour()
        {
            return LevelFours() == 1 && Bot.HasInExtra(King) && CanSearch()
                && Bot.Graveyard.Any(c => c.IsCode(Nunu, Zohah, Nauya, Saji, Aramasa, Kusanagi));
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
            if (Field(Masquerena) || !Bot.HasInExtra(Knight) || LimitSummons()) return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.IsCode(King, Token, NightSword, Zohah, Nunu, Nauya, Saji, Kusanagi, Aramasa, Keurse, Aron))
                .Where(g => Bot.GetFaceupMonsters().Any(c => !g.Contains(c) && c.HasType(CardType.Effect)))
                .OrderBy(g => g.Sum(c => c.Attack)).FirstOrDefault();
            if (group == null) return false;
            AI.SelectMaterials(group, HintMsg.LinkMaterial);
            return true;
        }

        private bool BreakBoard()
        {
            if (Field(Knight) || !EnemyBoard() || LimitSummons()
                || Enemy.GetMonsterCount() == 0 && Duel.Phase != DuelPhase.Main2) return false;
            List<ClientCard> group = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.HasType(CardType.Effect) && c.IsCode(King, Saji, Aramasa, NightSword, Zohah, Nunu, Nauya, Lizardose))
                .FirstOrDefault(g => g.Any(c => c.IsCode(King, Lizardose)));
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

            if ((source == SnakeRain || source == Zohah || source == Unicorn || source == Bao)
                && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Hand))
                return cards.Distinct().OrderBy(DiscardCost).Take(min).ToList();

            switch (source)
            {
                case Nunu:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, Grave(Zohah) || Hand(Zohah) ? Nauya : Zohah, Nauya, Zohah, Saji);
                    break;
                case Zohah:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, Nauya, Nunu, Keurse, Aron);
                    break;
                case Nauya:
                    if (hint == HintMsg.ToGrave)
                        return Prefer(cards, min, max, Grave(Keurse) ? Nunu : Keurse, Nunu, Aron);
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, Field(Keurse) && !Hand(Daybreak) || Hand(Lily) ? Daybreak : Lily, Lily, Daybreak);
                    break;
                case SnakeRain:
                    if (hint == HintMsg.ToGrave) return SnakeRainTargets(cards, min, max);
                    break;
                case Lily:
                    if (hint == HintMsg.ToGrave)
                    {
                        // The newly sent name counts toward the five-name revival threshold.
                        if (Bot.Graveyard.Where(c => c.HasRace(CardRace.Reptile)).Select(c => c.CurrentCode).Distinct().Count() == 4)
                        {
                            IList<ClientCard> fifth = Prefer(cards.Where(c => !Grave(c.Id)).ToList(), min, max,
                                NightSword, Aramasa, Saji, Keurse, Aron, Nunu, Nauya, Zohah, Kusanagi);
                            if (fifth != null) return fifth;
                        }
                        if (Grave(Nauya) && !Grave(Keurse) && !Field(Keurse) && Bot.GetMonsterCount() > 0)
                            return Prefer(cards, min, max, Keurse, NightSword, Nunu);
                        if (!Grave(Nunu) && !Used(Nunu, CardLocation.Grave)
                            && (Bot.GetMonsterCount() == 0 || Field(Nauya) || Field(Keurse) || Field(Zohah)))
                            return Prefer(cards, min, max, Nunu, NightSword, Nauya);
                        return Prefer(cards, min, max, NightSword, Aramasa, Saji, Aron, Nauya);
                    }
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Murakumo, Futsu, !_habakiriUsed ? Aramasa : Saji,
                            Keurse, Nauya, Aron, Nunu, Zohah);
                    break;
                case King:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, KingSearch(), Aron, Aramasa, Nauya, Nunu, Habakiri);
                    if (cards.All(c => c.Location == CardLocation.Overlay))
                        return Prefer(cards, min, max, Nunu, NightSword, Zohah, Nauya);
                    break;
                case Keurse:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Nauya, Zohah, Nunu);
                    return Prefer(cards, min, max, King, Token, Saji, Aramasa, Nunu, NightSword, Zohah, Kusanagi);
                case Daybreak:
                    if (hint == HintMsg.ToDeck) return Prefer(cards, min, max, NightSword, Kusanagi, Nunu, Zohah, Saji, Nauya);
                    if (hint == HintMsg.ToGrave)
                    {
                        if (Field(Unicorn) && Field(Nauya) && !Used(Nunu, CardLocation.Grave))
                            return Prefer(cards, min, max, Nunu, NightSword, Aron);
                        return Prefer(cards, min, max, NeedSerpent() ? NightSword : Aron, Aron, NightSword, Nunu, Saji);
                    }
                    return Prefer(cards, min, max, Keurse, Aron, Murakumo, NightSword, Nunu);
                case Aron:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, _habakiriUsed ? Nauya : Habakiri, Nunu, Saji, Aramasa);
                    return Prefer(cards, min, max, !Used(Futsu, CardLocation.Grave) ? Futsu : Zohah,
                        !Used(Murakumo, CardLocation.Grave) ? Murakumo : Zohah, Zohah, Token, King, Saji, Aramasa, NightSword);
                case Echidna:
                    if (hint == HintMsg.Faceup) return Threat(cards, min, max);
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, Habakiri, Aron, Murakumo, Nauya, Aramasa, Saji);
                    break;
                case Lizardose:
                    if (hint == HintMsg.Remove)
                        return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(), min, max,
                            Nunu, Zohah, NightSword, Saji, Aramasa, Kusanagi, Nauya, Keurse);
                    if (hint == HintMsg.Target)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, Token, Nauya, Lizardose);
                    break;
                case Unicorn:
                    if (hint == HintMsg.ToDeck) return Threat(cards, min, max);
                    break;
                case Bao:
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max);
                    if (hint == HintMsg.SpSummon)
                    {
                        if (Duel.Player == 0 && NeedsLevelFour())
                            return Prefer(cards, min, max, Nunu, Zohah, Nauya, Aramasa, Saji, Kusanagi);
                        return Prefer(cards, min, max, Murakumo, Futsu, Aron, Keurse, Saji, Aramasa, Kusanagi);
                    }
                    break;
                case Masquerena:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Knight, Unicorn);
                    if (hint == HintMsg.LinkMaterial)
                        return Prefer(cards, min, max, Masquerena, King, Zohah, Saji, Aramasa, NightSword,
                            Nunu, Nauya, Keurse, Aron, Futsu, Murakumo, Bao);
                    break;
                case Knight:
                    if (hint == HintMsg.Remove)
                    {
                        if (min == 1 && cards.All(c => c.Controller == 0))
                        {
                            ClientCard threatened = cards.FirstOrDefault(c => Duel.ChainTargets.Contains(c));
                            if (threatened != null) return new[] { threatened };
                        }
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, Knight, King, Aramasa, Saji);
                    }
                    break;
                case Habakiri:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Saji, Aramasa, Kusanagi);
                    if (hint == HintMsg.Release)
                        return Prefer(cards, min, max, Saji, Token, King, Aramasa, Kusanagi);
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !Hand(Ritual) ? Ritual : !Hand(Murakumo) ? Murakumo : Purification,
                            Prayers, Ritual, Purification, Futsu);
                    break;
                case Saji:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !Hand(Prayers) && !PrayersUsed() ? Prayers : !Hand(Ritual)
                            ? Ritual : Purification, Prayers, Ritual, Purification);
                    break;
                case Aramasa:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !_habakiriUsed && !Hand(Habakiri) ? Habakiri :
                            !Hand(Murakumo) && !Field(Murakumo) ? Murakumo : Futsu, Murakumo, Saji, Kusanagi);
                    break;
                case Kusanagi:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, Ritual, Prayers, Purification, Murakumo, Futsu);
                    break;
                case Prayers:
                    if (hint == HintMsg.Release)
                    {
                        _prayersTribute = true;
                        return Prefer(cards, min, max, Duel.Player == 1 ? Murakumo : Habakiri, Keurse,
                            Aron, NightSword, Nunu, Zohah, Kusanagi, Token, Murakumo, Futsu, Aramasa, Saji);
                    }
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, PrayersSearch(), Murakumo, Aramasa, Saji, Futsu);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Murakumo, Futsu, Aramasa, Saji, Kusanagi);
                    break;
                case Ritual:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Field(Murakumo) || Grave(Murakumo) ? Futsu : Murakumo,
                            Murakumo, Futsu, Habakiri);
                    if (hint == HintMsg.Release)
                    {
                        // SelectSubGroup asks one material at a time. Only the hand-summon
                        // mode offers deck tributes. Kusanagi recovers the spell for mode two.
                        if (cards.Any(c => c.Location == CardLocation.Deck))
                        {
                            bool sajiLive = CanSearch() && !Used(Saji, CardLocation.MonsterZone | CardLocation.Grave);
                            return Prefer(cards, min, max, Kusanagi, sajiLive ? Saji : NightSword, NightSword,
                                Saji, Nunu, Aramasa, Nauya, Aron);
                        }
                        return Prefer(cards, min, max, Aron, Murakumo, Habakiri, Keurse, Futsu, Saji, Kusanagi, Aramasa, NightSword);
                    }
                    break;
                case Futsu:
                case Murakumo:
                    if (hint == HintMsg.AddToHand)
                        return Prefer(cards, min, max, !Hand(Prayers) && !Bot.HasInSpellZone(Prayers) ? Prayers :
                            Purification, Purification, Ritual, Prayers, Saji);
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Murakumo, Aron, Saji, Aramasa, Kusanagi, Keurse, Nauya);
                    break;
                case Purification:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Murakumo, Futsu, Aron, Keurse, Saji);
                    if (cards.All(c => c.Location == CardLocation.MonsterZone))
                        return Prefer(cards, min, max, Token, King, Saji, Aramasa, NightSword, Murakumo, Futsu, Habakiri, Keurse, Aron);
                    break;
            }
            return null;
        }

        private int KingSearch()
        {
            if (!Used(Nauya, CardLocation.MonsterZone) && !Used(Nauya, CardLocation.Hand)
                && !Hand(Nauya) && !Grave(Nauya) && !Grave(Keurse) && Bot.HasInDeck(Keurse) && Bot.HasInDeck(Nauya))
                return Nauya;
            if (!_habakiriUsed && !Hand(Habakiri)) return Habakiri;
            if (!_normalUsed && Grave(Ritual) && !Hand(Ritual) && !Hand(Kusanagi)
                && !Used(Kusanagi, CardLocation.Grave | CardLocation.MonsterZone) && Bot.HasInDeck(Kusanagi)) return Kusanagi;
            if (!Hand(Aron) && !Grave(Aron) && !Field(Aron)) return Aron;
            return !Hand(Murakumo) && !Field(Murakumo) ? Murakumo : Aramasa;
        }

        private bool PrayersUsed()
        {
            return Used(Prayers, CardLocation.Hand) || Used(Prayers, CardLocation.SpellZone);
        }

        private int PrayersSearch()
        {
            if (_prayersTribute && Field(Saji) && !_habakiriUsed && !Hand(Habakiri)) return Aramasa;
            if (!_habakiriUsed && !Hand(Habakiri)) return Habakiri;
            if (!LimitSummons() && Bot.LifePoints > 800 && !Hand(Aramasa) && !Field(Aramasa)
                && !Used(Aramasa, CardLocation.MonsterZone) && !Used(Aramasa, CardLocation.Grave)) return Aramasa;
            return Hand(Murakumo) || Field(Murakumo) ? Futsu : Murakumo;
        }

        private int DiscardCost(ClientCard card)
        {
            if (card.IsCode(Keurse, Aron)) return 0;
            if (Bot.Hand.Count(c => c.IsCode(card.Id)) > 1 || card.IsCode(Habakiri) && _habakiriUsed && !Hand(Prayers)) return 1;
            if (card.IsCode(NightSword, Purification, Zohah)) return 2;
            if (card.IsCode(Habakiri, Ritual, Prayers, Murakumo, Futsu)) return 5;
            if (card.IsCode(Nunu, Nauya, Lily, Daybreak, Aramasa, Saji, _CardId.CalledByTheGrave)) return 4;
            return 3;
        }

        private IList<ClientCard> SnakeRainTargets(IList<ClientCard> cards, int min, int max)
        {
            // The first push is Nunu + Zohah. Sending Nauya and Keurse together
            // leaves the second push available even if King is negated.
            int[] priority = { Nunu, Nauya, Keurse, !EnemyBoard() && !CanNormalFour() && !_normalUsed && Bot.Hand.Count > 0 ?
                Zohah : NightSword, NightSword, Zohah, Aron, Saji, Aramasa };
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
            if (desc == Util.GetStringId(Prayers, 1))
                return Hand(Habakiri) && _habakiriUsed || Duel.Player == 1 && Field(Murakumo) && CanSearch()
                    || Duel.Player == 0 && Field(Saji) && !_habakiriUsed && Bot.LifePoints > 800 && !LimitSummons()
                        && Searchable(Aramasa) && Bot.Hand.Any(c => c.IsCode(Keurse, Aron, NightSword, Nunu, Zohah, Kusanagi));
            // Without a tribute the search and revival are mutually exclusive.
            if (desc == Util.GetStringId(Prayers, 2))
                return Bot.LifePoints <= 800 || CanSearch() && (_prayersTribute || !CanReviveRitual());
            if (desc == Util.GetStringId(Prayers, 3) || desc == Util.GetStringId(Prayers, 4))
                return Bot.LifePoints > 800 && !LimitSummons() && (Hand(Aramasa) || Hand(Saji) || Hand(Kusanagi)
                    || Grave(Aramasa) || Grave(Saji) || Grave(Kusanagi) || Grave(Murakumo) || Grave(Futsu));
            if (desc == Util.GetStringId(Daybreak, 2)) return CanMill();
            if (desc == Util.GetStringId(Lily, 0) || desc == Util.GetStringId(Murakumo, 4)
                || desc == Util.GetStringId(Futsu, 2) || desc == Util.GetStringId(Habakiri, 3)) return !LimitSummons();
            if (desc == Util.GetStringId(Unicorn, 1)) return DefaultCheckWhetherBotCanDraw() && Bot.Deck.Count > 1;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (desc == 210 && link != null && link.ActivatePlayer == 0 && link.IsActivateCode(Daybreak))
                return !LimitSummons() && !Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 1
                    && c.IsActivateCode(_CardId.NibiruThePrimalBeing));
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int ritual = Util.GetStringId(Ritual, Field(Murakumo) && Bot.HasInDeck(Futsu) ? 1 : 2);
            if (options.Contains(ritual)) return options.IndexOf(ritual);
            bool revive = Duel.Player == 0 && NeedsLevelFour() || UsefulRitualInGrave()
                && (Enemy.GetMonsterCount() >= 2 || !EnemyBoard());
            int bao = Util.GetStringId(Bao, revive ? 3 : 2);
            if (options.Contains(bao)) return options.IndexOf(bao);
            return base.OnSelectOption(options);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            // Keep the Extra Monster Zone free for the Spider -> Lizardose ladder.
            if (cardId == King && player == 0 && location == CardLocation.MonsterZone)
            {
                foreach (int zone in new[] { 4, 1, 16, 2, 8 })
                    if ((available & zone) != 0) return zone;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }
    }
}
