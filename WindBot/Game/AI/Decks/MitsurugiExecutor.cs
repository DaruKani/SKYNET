using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Mitsurugi", "AI_Mitsurugi")]
    public class MitsurugiExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Aramasa = 40543231; // Mitsurugi no Mikoto, Aramasa
            public const int Habakiri = 13332685; // Ame no Habakiri no Mitsurugi
            public const int Manju = 95492061; // Manju of the Ten Thousand Hands
            public const int Saji = 18176525; // Mitsurugi no Mikoto, Saji
            public const int Kusanagi = 82782870; // Mitsurugi no Mikoto, Kusanagi
            public const int Futsu = 55397172; // Futsu no Mitama no Mitsurugi
            public const int Murakumo = 19899073; // Ame no Murakumo no Mitsurugi
            public const int Serpent = 20295753; // Night Sword Serpent
            public const int Nibiru = 27204311; // Nibiru, the Primal Being
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int Prayers = 45171524; // Mitsurugi Prayers
            public const int Ritual = 81560239; // Mitsurugi Ritual
            public const int Mirror = 49721684; // Mitsurugi Mirror
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int Purification = 17954937; // Mitsurugi Great Purification
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int King = 11398059; // King of the Feral Imps
            public const int Granite = 32530043; // Gallant Granite
            public const int PhotonLord = 8165596; // Number 90: Galaxy-Eyes Photon Lord
            public const int Masquerena = 65741786; // I:P Masquerena
            public const int LittleKnight = 29301450; // S:P Little Knight
        }

        // Only observed attempts go here. In particular an Ash on Aramasa does
        // not imply we received Habakiri, and its reveal is once per duel.
        private bool _revealed;
        private bool _normalUsed;
        private readonly HashSet<int> _attempted = new HashSet<int>();
        private ChainInfo _ritualLink;
        private int _firstTribute;
        private bool _fromHand;

        public MitsurugiExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.PhotonLord, () => Ready() && Respond()
                && ActivateDescription != Util.GetStringId(CardId.PhotonLord, 1));
            AddExecutor(ExecutorType.Activate, CardId.Purification, UsePurification);
            AddExecutor(ExecutorType.Activate, CardId.Murakumo, UseMurakumo);
            AddExecutor(ExecutorType.Activate, CardId.Futsu, UseFutsu);
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, UseLittleKnight);
            AddExecutor(ExecutorType.Activate, CardId.Nibiru, UseNibiru);

            AddExecutor(ExecutorType.Activate, CardId.Habakiri, UseHabakiri);
            AddExecutor(ExecutorType.Activate, CardId.Aramasa, UseMikoto);
            AddExecutor(ExecutorType.Activate, CardId.Serpent, () => Ready() && Card.Location == CardLocation.Grave
                && (!OpponentDrawsForAllSummons() || BeforeBattle()));
            AddExecutor(ExecutorType.Activate, CardId.Saji, UseMikoto);
            AddExecutor(ExecutorType.Activate, CardId.Kusanagi, UseMikoto);
            AddExecutor(ExecutorType.Activate, CardId.Manju, Search);
            AddExecutor(ExecutorType.Activate, CardId.King, Search);
            AddExecutor(ExecutorType.Activate, CardId.Granite, () => Search() && !Hand(CardId.Nibiru)
                && Searchable(CardId.Nibiru) && ActivateDescription != Util.GetStringId(CardId.Granite, 1));
            AddExecutor(ExecutorType.Activate, CardId.Masquerena, UseMasquerena);

            AddExecutor(ExecutorType.Summon, CardId.Kusanagi, () => !Used(CardId.Kusanagi)
                && !Hand(CardId.Ritual) && Bot.HasInGraveyardOrInBanished(CardId.Ritual));
            AddExecutor(ExecutorType.Summon, CardId.Aramasa, () => NeedStarter() && !Used(CardId.Aramasa));
            AddExecutor(ExecutorType.Summon, CardId.Manju, () => NeedStarter()
                || (!Hand(CardId.Ritual) && !Field(CardId.Habakiri) && Searchable(CardId.Ritual)));
            AddExecutor(ExecutorType.Summon, CardId.Saji, () => !Used(CardId.Saji) && !Hand(CardId.Ritual)
                && (Hand(CardId.Habakiri) || Hand(CardId.Murakumo) || Hand(CardId.Futsu)) && Searchable(CardId.Ritual));

            AddExecutor(ExecutorType.Activate, CardId.Ritual, UseRitual);
            AddExecutor(ExecutorType.SpSummon, CardId.King, MakeKing);
            AddExecutor(ExecutorType.Activate, CardId.Mirror, UseMirror);
            AddExecutor(ExecutorType.Activate, CardId.Prayers, UsePrayers);

            // A revived Mikoto and the reserved normal summon make Granite.
            AddExecutor(ExecutorType.Summon, CardId.Aramasa, () => !Used(CardId.Aramasa) || HasLevelFour());
            AddExecutor(ExecutorType.Summon, CardId.Saji, () => !Used(CardId.Saji) || HasLevelFour());
            AddExecutor(ExecutorType.Summon, CardId.Kusanagi, () => HasLevelFour()
                || (!Used(CardId.Kusanagi) && (Grave(CardId.Prayers) || Grave(CardId.Purification) || Grave(CardId.Aramasa))));
            AddExecutor(ExecutorType.Summon, CardId.Manju, () => HasLevelFour() || DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Summon, CardId.Serpent, HasLevelFour);
            AddExecutor(ExecutorType.SpSummon, CardId.Granite, () => !HoldExtraDeck() && !Hand(CardId.Nibiru) && Searchable(CardId.Nibiru)
                && !Used(CardId.Granite) && Pair(4, CardId.Aramasa, CardId.Kusanagi, CardId.Saji, CardId.Serpent, CardId.Manju));
            AddExecutor(ExecutorType.SpSummon, CardId.LittleKnight, MakeLittleKnight);
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, MakeMasquerena);
            AddExecutor(ExecutorType.SpSummon, CardId.PhotonLord, () => !HoldExtraDeck() && !BeforeBattle() && !Field(CardId.PhotonLord)
                && Field(CardId.Futsu) && Field(CardId.Habakiri) && Field(CardId.Murakumo) && Pair(8, CardId.Murakumo, CardId.Habakiri));
            AddExecutor(ExecutorType.SpellSet, CardId.Purification, () => Bot.GetSpellCountWithoutField() < 5);
            FinishRoutes();
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            if (Duel.LastSummonPlayer == 0)
                _normalUsed = true;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null)
                return;
            if (card.IsCode(CardId.Habakiri) && card.Location == CardLocation.Hand)
                _revealed = true;
            if (card.IsCode(CardId.Aramasa, CardId.Saji, CardId.Kusanagi, CardId.Granite, CardId.Prayers, CardId.LittleKnight)
                || (card.IsCode(CardId.Habakiri, CardId.Murakumo, CardId.Futsu) && (card.Location == CardLocation.Grave || card.Location == CardLocation.Removed)))
                _attempted.Add(card.Id);
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            _ritualLink = null;
            _firstTribute = 0;
            _fromHand = false;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _normalUsed = false;
            _attempted.Clear();
        }

        private bool Used(int id) { return _attempted.Contains(id); }
        private bool Search() { return Ready() && DefaultCheckWhetherBotCanSearch(); }
        private bool HasLevelFour() { return Bot.GetFaceupMonsters().Any(c => c.Level == 4); }
        private bool BeforeBattle() { return Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && Duel.MainPhase.CanBattlePhase; }

        private bool OpponentDrawsForAllSummons()
        {
            return Duel.Player == 0 && enemyResolvedEffectIdList.Contains(_CardId.MaxxC);
        }

        private bool HoldExtraDeck()
        {
            return !BeforeBattle() && (Field(CardId.Murakumo) || Field(CardId.Futsu))
                && (OpponentDrawsForAllSummons() || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos));
        }

        private bool NeedStarter()
        {
            return !_revealed && !Hand(CardId.Habakiri) && !Field(CardId.Habakiri) && Searchable(CardId.Habakiri);
        }

        private bool UseMikoto()
        {
            // All three share the optional destruction replacement in c*.lua.
            if (ActivateDescription == 96)
                return Field(CardId.Habakiri) || Field(CardId.Murakumo) || Field(CardId.Futsu);
            return Ready() && (Card.IsCode(CardId.Kusanagi) || DefaultCheckWhetherBotCanSearch());
        }

        private bool UseHabakiri()
        {
            if (Card.Location != CardLocation.Hand)
                return Search();
            return !_revealed && Ready() && (DefaultCheckWhetherBotCanSearch()
                || (Grave(CardId.Ritual) && Bot.HasInDeck(CardId.Kusanagi) && !Used(CardId.Kusanagi)));
        }

        private bool UseRitual()
        {
            if (!Ready() || (OpponentDrawsForAllSummons() && HoldExtraDeck()))
                return false;
            // Avoid trading a live board for a duplicate ritual.
            return !Field(CardId.Futsu) || !Field(CardId.Murakumo)
                || (!Field(CardId.Habakiri) && Hand(CardId.Habakiri) && DefaultCheckWhetherBotCanSearch());
        }

        private bool MakeKing()
        {
            if (!DefaultCheckWhetherBotCanSearch() || Field(CardId.King) || HoldExtraDeck())
                return false;
            bool needFutsu = !Field(CardId.Futsu) && !Hand(CardId.Futsu) && Searchable(CardId.Futsu);
            return (NeedStarter() || needFutsu)
                && Pair(4, CardId.Serpent, CardId.Aramasa, CardId.Kusanagi, CardId.Manju, CardId.Saji);
        }

        private bool UseMirror()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return true;
            if (OpponentDrawsForAllSummons() && HoldExtraDeck())
                return false;
            return (!Field(CardId.Futsu) && (Hand(CardId.Futsu) || Grave(CardId.Futsu)))
                || (!Field(CardId.Murakumo) && (Hand(CardId.Murakumo) || Grave(CardId.Murakumo)))
                || (!Field(CardId.Habakiri) && (Hand(CardId.Habakiri) || Grave(CardId.Habakiri)));
        }

        private bool CanPayPrayers()
        {
            return Bot.LifePoints > 800 && Field(CardId.Futsu) && !Used(CardId.Futsu) && !HoldExtraDeck()
                && (Grave(CardId.Saji) || Grave(CardId.Kusanagi) || Grave(CardId.Aramasa));
        }

        private bool NeedSaji()
        {
            return _revealed && Hand(CardId.Habakiri) && !Hand(CardId.Ritual) && !_normalUsed
                && !Used(CardId.Saji) && !Hand(CardId.Saji) && Searchable(CardId.Saji);
        }

        private bool CanReviveMurakumo()
        {
            return Bot.Graveyard.Any(c => c.IsCode(CardId.Murakumo) && c.IsCanRevive());
        }

        private bool UsePrayers()
        {
            if (!Ready())
                return false;
            if (Duel.Player == 1)
                return Bot.LifePoints > 800 && CanReviveMurakumo() && Enemy.GetMonsterCount() > 0
                    && (Respond() || Duel.CurrentChain.Count == 0);
            if (Duel.CurrentChain.Count > 0 || CurrentTiming != -1 || !DefaultCheckWhetherBotCanSearch()
                || !Bot.HasInDeck(CardId.Habakiri, CardId.Aramasa, CardId.Kusanagi, CardId.Saji, CardId.Futsu, CardId.Murakumo))
                return false;
            return CanPayPrayers() || NeedStarter() || NeedSaji() || (!Field(CardId.Futsu) && !Hand(CardId.Futsu) && Hand(CardId.Mirror))
                || (!Hand(CardId.Ritual) && Grave(CardId.Ritual) && !_normalUsed && !Used(CardId.Kusanagi))
                || (Hand(CardId.Ritual) && !Hand(CardId.Habakiri) && !Field(CardId.Habakiri));
        }

        private bool MakeMasquerena()
        {
            if (BeforeBattle() || HoldExtraDeck() || Field(CardId.Masquerena) || !Bot.HasInExtra(CardId.LittleKnight))
                return false;
            // Send Murakumo to the GY for Futsu unless Saji is available to
            // leave both other Level 8s on the field for Photon Lord.
            int[] priorities = { CardId.King, CardId.Granite, CardId.Saji, CardId.Kusanagi, CardId.Aramasa, CardId.Manju, CardId.Serpent, CardId.Murakumo };
            var materials = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.IsCode(priorities) && (!c.IsCode(CardId.Murakumo) || Field(CardId.Futsu)))
                .OrderBy(pair => pair.Sum(c => Array.IndexOf(priorities, c.Id))).FirstOrDefault();
            if (materials == null)
                return false;
            AI.SelectMaterials(materials);
            return true;
        }

        private bool MakeLittleKnight()
        {
            // Going second, convert a spent rank 4 into permanent removal.
            // Banishing a card also forfeits direct attacks for the turn.
            if (Field(CardId.LittleKnight) || Used(CardId.LittleKnight) || HoldExtraDeck()
                || !Enemy.GetFaceupMonsters().Any(c => !c.IsShouldNotBeMonsterTarget()
                    && (c.Attack >= 3000 || c.IsMonsterDangerous() || c.IsMonsterInvincible())))
                return false;
            var pair = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.HasType(CardType.Effect) && (c.IsCode(CardId.King, CardId.Granite, CardId.Saji, CardId.Kusanagi, CardId.Aramasa, CardId.Manju, CardId.Serpent)
                    || (c.IsCode(CardId.Murakumo) && Field(CardId.Futsu))))
                .Where(group => group.Any(c => c.IsCode(CardId.King, CardId.Granite)))
                .OrderBy(group => group.Sum(c => c.Attack)).FirstOrDefault();
            if (pair == null)
                return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private bool UseMasquerena()
        {
            return Ready() && Duel.Player == 1 && Bot.HasInExtra(CardId.LittleKnight)
                && (EnemyBoard() || (Util.IsChainTarget(Card) && Enemy.Graveyard.Count > 0))
                && (Respond() || Duel.CurrentChain.Count == 0);
        }

        private bool UseFutsu()
        {
            if (Card.Location != CardLocation.MonsterZone)
                return Search();
            // Keep the last spot for Murakumo after Photon Lord detaches it.
            if (!Ready())
                return false;
            return CanReviveMurakumo() || Bot.GetMonstersInMainZone().Count < 4
                || !Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.PhotonLord) && c.Overlays.Contains(CardId.Murakumo));
        }

        private bool UsePurification()
        {
            if (!Ready())
                return false;
            if (Card.Location != CardLocation.Grave)
                return Respond();
            if (Duel.CurrentChain.Count > 0 && !Respond())
                return false;
            return (CanReviveMurakumo() && Enemy.GetMonsterCount() > 0)
                || (Duel.Player == 0 && Grave(CardId.Futsu) && !Field(CardId.Futsu) && HasLevelFour());
        }

        private bool UseMurakumo()
        {
            if (Card.Location != CardLocation.MonsterZone)
                return Search();
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Murakumo, 1))
                return Respond();
            return Enemy.GetMonsterCount() > 0 || (ActivateDescription == -1 && Respond());
        }

        private bool UseLittleKnight()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.LittleKnight, 1) || (ActivateDescription == -1 && Respond()))
                return Respond() && Enemy.GetFaceupMonsters().Count > 0;
            return EnemyBoard() || (Duel.Player == 1 && Enemy.Graveyard.Count > 0);
        }

        private bool UseNibiru()
        {
            int opposing = Enemy.GetFaceupMonsters().Count;
            return Ready() && Duel.Player == 1 && (Duel.CurrentChain.Count == 0 || Respond())
                && (opposing >= 3 || (opposing >= 2 && !Field(CardId.Masquerena) && !Field(CardId.PhotonLord)));
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Ritual))
            {
                // Script offsets 1 and 2 mean summon from Deck and hand respectively.
                bool deck = Field(CardId.Habakiri) || (!DefaultCheckWhetherBotCanSearch() && Enemy.GetMonsterCount() > 0);
                int index = options.IndexOf(Util.GetStringId(CardId.Ritual, deck ? 1 : 2));
                if (index >= 0)
                    return index;
                index = options.IndexOf(Util.GetStringId(CardId.Ritual, deck ? 2 : 1));
                if (index >= 0)
                    return index;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Prayers))
            {
                if (desc == Util.GetStringId(CardId.Prayers, 1))
                    return Duel.Player == 0 && CanPayPrayers();
                if (desc == Util.GetStringId(CardId.Prayers, 2))
                    return Duel.Player == 0 || Bot.LifePoints <= 800 || !CanReviveMurakumo();
                if (desc == Util.GetStringId(CardId.Prayers, 3))
                    return Bot.LifePoints > 800 && Bot.GetMonstersInMainZone().Count < 5;
                if (desc == Util.GetStringId(CardId.Prayers, 4))
                    return true;
            }
            if (link != null && link.IsActivateCode(CardId.Habakiri) && desc == Util.GetStringId(CardId.Habakiri, 3))
                return !OpponentDrawsForAllSummons() || BeforeBattle() || !Field(CardId.Murakumo);
            if (link != null && ((link.IsActivateCode(CardId.Murakumo) && desc == Util.GetStringId(CardId.Murakumo, 4))
                || (link.IsActivateCode(CardId.Futsu) && desc == Util.GetStringId(CardId.Futsu, 2))))
                return true;
            if (desc == Util.GetStringId(CardId.Murakumo, 3))
                return Bot.Hand.Count > 1 || Duel.Player == 0;
            return base.OnSelectYesNo(desc);
        }

        // Recompute the route at resolution. An Aramasa already on the field
        // needs Serpent as its rank 4 partner. A Prayers opener can instead
        // search and normal summon Kusanagi, freeing the second deck tribute.
        private int[] OpeningTributes()
        {
            if (HasLevelFour())
                return new[] { CardId.Serpent, CardId.Kusanagi, CardId.Aramasa, CardId.Saji };
            if (Used(CardId.Prayers) && !_normalUsed && !Used(CardId.Aramasa) && Live(CardId.Kusanagi)
                && Live(CardId.Serpent) && DefaultCheckWhetherBotCanSearch())
                return new[] { CardId.Aramasa, CardId.Serpent, CardId.Kusanagi, CardId.Saji };
            return new[] { CardId.Aramasa, CardId.Kusanagi, CardId.Saji, CardId.Serpent };
        }

        private IList<ClientCard> SelectRitual(int source, IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            ChainInfo link = RouteLink();
            if (hint == HintMsg.SpSummon)
            {
                _ritualLink = link;
                _firstTribute = 0;
                _fromHand = source == CardId.Ritual && cards.Any(c => c.Location == CardLocation.Hand);
                if (source == CardId.Mirror && !Field(CardId.Futsu))
                    return Prefer(cards, min, max, CardId.Futsu, CardId.Murakumo, CardId.Habakiri);
                if (_fromHand && !Field(CardId.Habakiri))
                    return Prefer(cards, min, max, CardId.Habakiri, CardId.Murakumo, CardId.Futsu);
                return Field(CardId.Murakumo) ? Prefer(cards, min, max, CardId.Futsu, CardId.Habakiri, CardId.Murakumo)
                    : Prefer(cards, min, max, CardId.Murakumo, CardId.Habakiri, CardId.Futsu);
            }
            if (hint != HintMsg.Release)
                return null;
            if (min == 0 && cancelable)
                return new List<ClientCard>();

            // Group.SelectSubGroup sends one selection per material. Never pick
            // another copy of the first Mikoto while its partner is offered.
            bool handSummon = source == CardId.Ritual && ((_ritualLink == link && _fromHand)
                || cards.Any(c => c.Location == CardLocation.Deck));
            int[] priorities = handSummon ? OpeningTributes()
                : source == CardId.Mirror ? new[] { CardId.Murakumo, CardId.Habakiri, CardId.Aramasa, CardId.Saji, CardId.Kusanagi, CardId.Serpent, CardId.Futsu }
                : new[] { CardId.Habakiri, CardId.Aramasa, CardId.Kusanagi, CardId.Serpent, CardId.Saji, CardId.Murakumo, CardId.Futsu };
            var selected = new List<ClientCard>();
            if (_ritualLink != link)
            {
                _firstTribute = 0;
                _ritualLink = link;
            }
            foreach (int id in priorities)
            {
                if (id == _firstTribute)
                    continue;
                ClientCard pick = cards.Where(c => c.Controller == 0 && c.IsCode(id))
                    .OrderByDescending(c => c.Location == (handSummon ? CardLocation.Deck : CardLocation.MonsterZone))
                    .FirstOrDefault();
                if (pick != null)
                    selected.Add(pick);
                if (selected.Count >= Math.Max(1, min))
                    break;
            }
            if (selected.Count == 0 || selected.Count < min || selected.Count > max)
                return null;
            if (handSummon)
                _firstTribute = selected[0].Id;
            return selected;
        }

        private int[] SearchOrder(int source)
        {
            if (source == CardId.Aramasa || source == CardId.Manju || source == CardId.King)
            {
                if (NeedStarter())
                    return new[] { CardId.Habakiri, CardId.Futsu, CardId.Murakumo, CardId.Saji };
                if (source == CardId.Manju && !Hand(CardId.Ritual) && !Field(CardId.Habakiri))
                    return new[] { CardId.Ritual, CardId.Habakiri, CardId.Murakumo, CardId.Futsu };
                if (source == CardId.Aramasa && !_normalUsed && Used(CardId.Prayers) && !Hand(CardId.Kusanagi)
                    && Grave(CardId.Ritual) && !Hand(CardId.Ritual))
                    return new[] { CardId.Kusanagi, CardId.Futsu, CardId.Habakiri };
                if (!Hand(CardId.Futsu) && !Field(CardId.Futsu))
                    return new[] { CardId.Futsu, CardId.Habakiri, CardId.Murakumo, CardId.Saji };
                return new[] { CardId.Murakumo, CardId.Habakiri, CardId.Saji, CardId.Aramasa };
            }
            if (source == CardId.Kusanagi)
                return Hand(CardId.Ritual) ? new[] { CardId.Prayers, CardId.Purification, CardId.Mirror, CardId.Ritual, CardId.Aramasa }
                    : new[] { CardId.Ritual, CardId.Prayers, CardId.Mirror, CardId.Purification, CardId.Aramasa };
            if (source == CardId.Saji && !Hand(CardId.Ritual) && (Hand(CardId.Habakiri) || Hand(CardId.Futsu) || Hand(CardId.Murakumo)
                || (Field(CardId.Saji) && Bot.Hand.Any(c => c.IsCode(CardId.Saji, CardId.Serpent, CardId.Kusanagi, CardId.Aramasa)))))
                return new[] { CardId.Ritual, CardId.Mirror, CardId.Prayers, CardId.Purification };
            if (source == CardId.Habakiri && HoldExtraDeck() && !Bot.HasInHandOrInSpellZone(CardId.Purification))
                return new[] { CardId.Purification, CardId.Mirror, CardId.Prayers, CardId.Ritual };
            if (source == CardId.Habakiri && !Hand(CardId.Mirror) && !Field(CardId.Futsu))
                return new[] { CardId.Mirror, CardId.Prayers, CardId.Purification, CardId.Ritual };
            if (source == CardId.Habakiri && Hand(CardId.Mirror) && !Hand(CardId.Futsu) && !Field(CardId.Futsu) && !Grave(CardId.Futsu))
                return new[] { CardId.Futsu, CardId.Purification, CardId.Prayers, CardId.Ritual };
            if ((source == CardId.Murakumo || source == CardId.Saji) && !Used(CardId.Prayers) && !Hand(CardId.Prayers))
                return new[] { CardId.Prayers, CardId.Purification, CardId.Ritual, CardId.Mirror };
            if (!Bot.HasInHandOrInSpellZone(CardId.Purification))
                return new[] { CardId.Purification, CardId.Prayers, CardId.Ritual, CardId.Mirror, CardId.Aramasa };
            return new[] { CardId.Ritual, CardId.Aramasa, CardId.Prayers, CardId.Mirror, CardId.Kusanagi, CardId.Saji };
        }

        private IList<ClientCard> SelectPrayers(IList<ClientCard> cards, int min, int max, int hint)
        {
            if (hint == HintMsg.Release)
                return Prefer(cards.Where(c => c.Location == CardLocation.MonsterZone).ToList(), min, max, CardId.Futsu)
                    ?? Prefer(cards, min, max, CardId.Futsu, CardId.Habakiri, CardId.Murakumo, CardId.Aramasa, CardId.Kusanagi, CardId.Saji);
            if (hint == HintMsg.SpSummon)
            {
                if (Duel.Player == 1)
                    return Prefer(cards, min, max, CardId.Murakumo, CardId.Futsu, CardId.Habakiri, CardId.Saji);
                return _normalUsed ? Prefer(cards, min, max, CardId.Saji, CardId.Kusanagi, CardId.Aramasa)
                    : Prefer(cards, min, max, CardId.Kusanagi, CardId.Saji, CardId.Aramasa);
            }
            if (hint != HintMsg.AddToHand)
                return null;
            if (NeedStarter())
                return Prefer(cards, min, max, CardId.Habakiri, CardId.Aramasa, CardId.Saji);
            if (NeedSaji())
                return Prefer(cards, min, max, CardId.Saji, CardId.Kusanagi, CardId.Aramasa);
            if (!Field(CardId.Futsu) && !Grave(CardId.Futsu) && Hand(CardId.Mirror))
                return Prefer(cards, min, max, CardId.Futsu, CardId.Aramasa, CardId.Habakiri);
            if (!Hand(CardId.Ritual) && Grave(CardId.Ritual) && !_normalUsed && !Used(CardId.Kusanagi))
                return Prefer(cards, min, max, CardId.Kusanagi, CardId.Aramasa, CardId.Saji);
            return !_normalUsed && !Hand(CardId.Aramasa) ? Prefer(cards, min, max, CardId.Aramasa, CardId.Habakiri, CardId.Saji)
                : Prefer(cards, min, max, CardId.Habakiri, CardId.Aramasa, CardId.Saji, CardId.Kusanagi);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            switch (source)
            {
                case CardId.Ritual:
                case CardId.Mirror:
                    return SelectRitual(source, cards, min, max, hint, cancelable);
                case CardId.Prayers:
                    return SelectPrayers(cards, min, max, hint);
                case CardId.Habakiri:
                    if (hint == HintMsg.SpSummon || hint == HintMsg.Release)
                    {
                        if (!DefaultCheckWhetherBotCanSearch() && !Used(CardId.Kusanagi))
                            return Prefer(cards, min, max, CardId.Kusanagi, CardId.Saji, CardId.Aramasa);
                        return Used(CardId.Saji) ? Prefer(cards, min, max, CardId.Aramasa, CardId.Kusanagi, CardId.Saji, CardId.Serpent)
                            : Prefer(cards, min, max, CardId.Saji, CardId.Aramasa, CardId.Kusanagi, CardId.Serpent);
                    }
                    break;
                case CardId.Purification:
                    if (cards.All(c => c.Location == CardLocation.MonsterZone))
                        return Prefer(cards, min, max, Used(CardId.Habakiri) ? CardId.Murakumo : CardId.Habakiri,
                            CardId.Aramasa, CardId.Saji, CardId.Kusanagi, CardId.Serpent, CardId.Murakumo, CardId.Habakiri, CardId.Futsu);
                    return Prefer(cards, min, max, CardId.Murakumo, CardId.Futsu, CardId.Habakiri, CardId.Saji, CardId.Aramasa, CardId.Kusanagi);
                case CardId.Futsu:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.Murakumo, CardId.Habakiri, CardId.Saji, CardId.Aramasa, CardId.Kusanagi, CardId.King);
                    break;
                case CardId.Granite:
                case CardId.King:
                case CardId.PhotonLord:
                    if (cards.All(c => c.Location == CardLocation.Overlay))
                        return Prefer(cards, min, max, CardId.Murakumo, CardId.Aramasa, CardId.Kusanagi, CardId.Manju, CardId.Saji, CardId.Serpent, CardId.Habakiri);
                    if (source == CardId.Granite)
                        return Prefer(cards, min, max, CardId.Nibiru);
                    break;
                case CardId.Masquerena:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, CardId.LittleKnight);
                    break;
                case CardId.LittleKnight:
                    if (cards.Any(c => c.Controller == 1))
                        return Threat(cards, min, max);
                    if (cancelable)
                        return new List<ClientCard>();
                    if (cards.All(c => c.Location == CardLocation.MonsterZone))
                    {
                        if (min == 1 && max == 1)
                        {
                            ClientCard threatened = cards.Where(c => c.Controller == 0 && Util.IsChainTarget(c))
                                .OrderByDescending(c => c.Attack).FirstOrDefault();
                            if (threatened != null)
                                return new List<ClientCard> { threatened };
                        }
                        return Prefer(cards, min, max, CardId.LittleKnight, CardId.Saji, CardId.Aramasa, CardId.Kusanagi, CardId.Habakiri, CardId.Murakumo, CardId.Futsu);
                    }
                    break;
            }
            if (hint == HintMsg.AddToHand && (source == CardId.Habakiri || source == CardId.Futsu || source == CardId.Murakumo
                || source == CardId.Aramasa || source == CardId.Manju || source == CardId.King || source == CardId.Kusanagi || source == CardId.Saji))
                return Prefer(cards, min, max, SearchOrder(source));
            return null;
        }

        public override IList<ClientCard> OnSelectLinkMaterial(IList<ClientCard> cards, int min, int max)
        {
            // Masquerena itself can be preselected by the core.
            if (Duel.Player == 1 && Field(CardId.Masquerena))
                return Prefer(cards, min, max, CardId.Masquerena, CardId.Saji, CardId.Aramasa, CardId.Kusanagi, CardId.Serpent,
                    CardId.King, CardId.Granite, CardId.Murakumo, CardId.Habakiri, CardId.PhotonLord, CardId.Futsu);
            return base.OnSelectLinkMaterial(cards, min, max);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == 27204312 || cardId == CardId.PhotonLord || cardId == CardId.Saji
                || (cardId == CardId.Futsu && !BeforeBattle()) || (cardId == CardId.Kusanagi && Duel.Player == 1))
                && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }
    }
}
