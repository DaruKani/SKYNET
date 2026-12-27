using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Mitsurugi", "AI_Mitsurugi")]
    public class MitsurugiExecutor : RouteExecutor
    {
        private const int Habakiri = 13332685;
        private const int Murakumo = 19899073;
        private const int Futsu = 55397172;
        private const int Aramasa = 40543231;
        private const int Kusanagi = 82782870;
        private const int Saji = 18176525;
        private const int Serpent = 20295753;
        private const int Manju = 95492061;
        private const int Nibiru = 27204311;
        private const int Prayers = 45171524;
        private const int Ritual = 81560239;
        private const int Mirror = 49721684;
        private const int Purification = 17954937;
        private const int King = 11398059;
        private const int Granite = 32530043;
        private const int PhotonLord = 8165596;
        private const int Masquerena = 65741786;
        private const int LittleKnight = 29301450;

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
            AddExecutor(ExecutorType.Activate, PhotonLord, () => Ready() && Respond()
                && ActivateDescription != Util.GetStringId(PhotonLord, 1));
            AddExecutor(ExecutorType.Activate, Purification, UsePurification);
            AddExecutor(ExecutorType.Activate, Murakumo, UseMurakumo);
            AddExecutor(ExecutorType.Activate, Futsu, UseFutsu);
            AddExecutor(ExecutorType.Activate, LittleKnight, UseLittleKnight);
            AddExecutor(ExecutorType.Activate, Nibiru, UseNibiru);

            AddExecutor(ExecutorType.Activate, Habakiri, UseHabakiri);
            AddExecutor(ExecutorType.Activate, Aramasa, UseMikoto);
            AddExecutor(ExecutorType.Activate, Serpent, () => Ready() && Card.Location == CardLocation.Grave
                && (!OpponentDrawsForAllSummons() || BeforeBattle()));
            AddExecutor(ExecutorType.Activate, Saji, UseMikoto);
            AddExecutor(ExecutorType.Activate, Kusanagi, UseMikoto);
            AddExecutor(ExecutorType.Activate, Manju, Search);
            AddExecutor(ExecutorType.Activate, King, Search);
            AddExecutor(ExecutorType.Activate, Granite, () => Search() && !Hand(Nibiru)
                && Searchable(Nibiru) && ActivateDescription != Util.GetStringId(Granite, 1));
            AddExecutor(ExecutorType.Activate, Masquerena, UseMasquerena);

            AddExecutor(ExecutorType.Summon, Kusanagi, () => !Used(Kusanagi)
                && !Hand(Ritual) && Bot.HasInGraveyardOrInBanished(Ritual));
            AddExecutor(ExecutorType.Summon, Aramasa, () => NeedStarter() && !Used(Aramasa));
            AddExecutor(ExecutorType.Summon, Manju, () => NeedStarter()
                || (!Hand(Ritual) && !Field(Habakiri) && Searchable(Ritual)));
            AddExecutor(ExecutorType.Summon, Saji, () => !Used(Saji) && !Hand(Ritual)
                && (Hand(Habakiri) || Hand(Murakumo) || Hand(Futsu)) && Searchable(Ritual));

            AddExecutor(ExecutorType.Activate, Ritual, UseRitual);
            AddExecutor(ExecutorType.SpSummon, King, MakeKing);
            AddExecutor(ExecutorType.Activate, Mirror, UseMirror);
            AddExecutor(ExecutorType.Activate, Prayers, UsePrayers);

            // A revived Mikoto and the reserved normal summon make Granite.
            AddExecutor(ExecutorType.Summon, Aramasa, () => !Used(Aramasa) || HasLevelFour());
            AddExecutor(ExecutorType.Summon, Saji, () => !Used(Saji) || HasLevelFour());
            AddExecutor(ExecutorType.Summon, Kusanagi, () => HasLevelFour()
                || (!Used(Kusanagi) && (Grave(Prayers) || Grave(Purification) || Grave(Aramasa))));
            AddExecutor(ExecutorType.Summon, Manju, () => HasLevelFour() || DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Summon, Serpent, HasLevelFour);
            AddExecutor(ExecutorType.SpSummon, Granite, () => !HoldExtraDeck() && !Hand(Nibiru) && Searchable(Nibiru)
                && !Used(Granite) && Pair(4, Aramasa, Kusanagi, Saji, Serpent, Manju));
            AddExecutor(ExecutorType.SpSummon, LittleKnight, MakeLittleKnight);
            AddExecutor(ExecutorType.SpSummon, Masquerena, MakeMasquerena);
            AddExecutor(ExecutorType.SpSummon, PhotonLord, () => !HoldExtraDeck() && !BeforeBattle() && !Field(PhotonLord)
                && Field(Futsu) && Field(Habakiri) && Field(Murakumo) && Pair(8, Murakumo, Habakiri));
            AddExecutor(ExecutorType.SpellSet, Purification, () => Bot.GetSpellCountWithoutField() < 5);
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
            if (card.IsCode(Habakiri) && card.Location == CardLocation.Hand)
                _revealed = true;
            if (card.IsCode(Aramasa, Saji, Kusanagi, Granite, Prayers, LittleKnight)
                || (card.IsCode(Habakiri, Murakumo, Futsu) && (card.Location == CardLocation.Grave || card.Location == CardLocation.Removed)))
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
            return !BeforeBattle() && (Field(Murakumo) || Field(Futsu))
                && (OpponentDrawsForAllSummons() || enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos));
        }

        private bool NeedStarter()
        {
            return !_revealed && !Hand(Habakiri) && !Field(Habakiri) && Searchable(Habakiri);
        }

        private bool UseMikoto()
        {
            // All three share the optional destruction replacement in c*.lua.
            if (ActivateDescription == 96)
                return Field(Habakiri) || Field(Murakumo) || Field(Futsu);
            return Ready() && (Card.IsCode(Kusanagi) || DefaultCheckWhetherBotCanSearch());
        }

        private bool UseHabakiri()
        {
            if (Card.Location != CardLocation.Hand)
                return Search();
            return !_revealed && Ready() && (DefaultCheckWhetherBotCanSearch()
                || (Grave(Ritual) && Bot.HasInDeck(Kusanagi) && !Used(Kusanagi)));
        }

        private bool UseRitual()
        {
            if (!Ready() || (OpponentDrawsForAllSummons() && HoldExtraDeck()))
                return false;
            // Avoid trading a live board for a duplicate ritual.
            return !Field(Futsu) || !Field(Murakumo)
                || (!Field(Habakiri) && Hand(Habakiri) && DefaultCheckWhetherBotCanSearch());
        }

        private bool MakeKing()
        {
            if (!DefaultCheckWhetherBotCanSearch() || Field(King) || HoldExtraDeck())
                return false;
            bool needFutsu = !Field(Futsu) && !Hand(Futsu) && Searchable(Futsu);
            return (NeedStarter() || needFutsu)
                && Pair(4, Serpent, Aramasa, Kusanagi, Manju, Saji);
        }

        private bool UseMirror()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return true;
            if (OpponentDrawsForAllSummons() && HoldExtraDeck())
                return false;
            return (!Field(Futsu) && (Hand(Futsu) || Grave(Futsu)))
                || (!Field(Murakumo) && (Hand(Murakumo) || Grave(Murakumo)))
                || (!Field(Habakiri) && (Hand(Habakiri) || Grave(Habakiri)));
        }

        private bool CanPayPrayers()
        {
            return Bot.LifePoints > 800 && Field(Futsu) && !Used(Futsu) && !HoldExtraDeck()
                && (Grave(Saji) || Grave(Kusanagi) || Grave(Aramasa));
        }

        private bool NeedSaji()
        {
            return _revealed && Hand(Habakiri) && !Hand(Ritual) && !_normalUsed
                && !Used(Saji) && !Hand(Saji) && Searchable(Saji);
        }

        private bool CanReviveMurakumo()
        {
            return Bot.Graveyard.Any(c => c.IsCode(Murakumo) && c.IsCanRevive());
        }

        private bool UsePrayers()
        {
            if (!Ready())
                return false;
            if (Duel.Player == 1)
                return Bot.LifePoints > 800 && CanReviveMurakumo() && Enemy.GetMonsterCount() > 0
                    && (Respond() || Duel.CurrentChain.Count == 0);
            if (Duel.CurrentChain.Count > 0 || CurrentTiming != -1 || !DefaultCheckWhetherBotCanSearch()
                || !Bot.HasInDeck(Habakiri, Aramasa, Kusanagi, Saji, Futsu, Murakumo))
                return false;
            return CanPayPrayers() || NeedStarter() || NeedSaji() || (!Field(Futsu) && !Hand(Futsu) && Hand(Mirror))
                || (!Hand(Ritual) && Grave(Ritual) && !_normalUsed && !Used(Kusanagi))
                || (Hand(Ritual) && !Hand(Habakiri) && !Field(Habakiri));
        }

        private bool MakeMasquerena()
        {
            if (BeforeBattle() || HoldExtraDeck() || Field(Masquerena) || !Bot.HasInExtra(LittleKnight))
                return false;
            // Send Murakumo to the GY for Futsu unless Saji is available to
            // leave both other Level 8s on the field for Photon Lord.
            int[] priorities = { King, Granite, Saji, Kusanagi, Aramasa, Manju, Serpent, Murakumo };
            var materials = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.IsCode(priorities) && (!c.IsCode(Murakumo) || Field(Futsu)))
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
            if (Field(LittleKnight) || Used(LittleKnight) || HoldExtraDeck()
                || !Enemy.GetFaceupMonsters().Any(c => !c.IsShouldNotBeMonsterTarget()
                    && (c.Attack >= 3000 || c.IsMonsterDangerous() || c.IsMonsterInvincible())))
                return false;
            var pair = Util.GetLinkMaterials(Bot.GetFaceupMonsters(), 2, 2, 2,
                c => c.HasType(CardType.Effect) && (c.IsCode(King, Granite, Saji, Kusanagi, Aramasa, Manju, Serpent)
                    || (c.IsCode(Murakumo) && Field(Futsu))))
                .Where(group => group.Any(c => c.IsCode(King, Granite)))
                .OrderBy(group => group.Sum(c => c.Attack)).FirstOrDefault();
            if (pair == null)
                return false;
            AI.SelectMaterials(pair);
            return true;
        }

        private bool UseMasquerena()
        {
            return Ready() && Duel.Player == 1 && Bot.HasInExtra(LittleKnight)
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
                || !Bot.GetFaceupMonsters().Any(c => c.IsCode(PhotonLord) && c.Overlays.Contains(Murakumo));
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
                || (Duel.Player == 0 && Grave(Futsu) && !Field(Futsu) && HasLevelFour());
        }

        private bool UseMurakumo()
        {
            if (Card.Location != CardLocation.MonsterZone)
                return Search();
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(Murakumo, 1))
                return Respond();
            return Enemy.GetMonsterCount() > 0 || (ActivateDescription == -1 && Respond());
        }

        private bool UseLittleKnight()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(LittleKnight, 1) || (ActivateDescription == -1 && Respond()))
                return Respond() && Enemy.GetFaceupMonsters().Count > 0;
            return EnemyBoard() || (Duel.Player == 1 && Enemy.Graveyard.Count > 0);
        }

        private bool UseNibiru()
        {
            int opposing = Enemy.GetFaceupMonsters().Count;
            return Ready() && Duel.Player == 1 && (Duel.CurrentChain.Count == 0 || Respond())
                && (opposing >= 3 || (opposing >= 2 && !Field(Masquerena) && !Field(PhotonLord)));
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(Ritual))
            {
                // Script offsets 1 and 2 mean summon from Deck and hand respectively.
                bool deck = Field(Habakiri) || (!DefaultCheckWhetherBotCanSearch() && Enemy.GetMonsterCount() > 0);
                int index = options.IndexOf(Util.GetStringId(Ritual, deck ? 1 : 2));
                if (index >= 0)
                    return index;
                index = options.IndexOf(Util.GetStringId(Ritual, deck ? 2 : 1));
                if (index >= 0)
                    return index;
            }
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(Prayers))
            {
                if (desc == Util.GetStringId(Prayers, 1))
                    return Duel.Player == 0 && CanPayPrayers();
                if (desc == Util.GetStringId(Prayers, 2))
                    return Duel.Player == 0 || Bot.LifePoints <= 800 || !CanReviveMurakumo();
                if (desc == Util.GetStringId(Prayers, 3))
                    return Bot.LifePoints > 800 && Bot.GetMonstersInMainZone().Count < 5;
                if (desc == Util.GetStringId(Prayers, 4))
                    return true;
            }
            if (link != null && link.IsActivateCode(Habakiri) && desc == Util.GetStringId(Habakiri, 3))
                return !OpponentDrawsForAllSummons() || BeforeBattle() || !Field(Murakumo);
            if (link != null && ((link.IsActivateCode(Murakumo) && desc == Util.GetStringId(Murakumo, 4))
                || (link.IsActivateCode(Futsu) && desc == Util.GetStringId(Futsu, 2))))
                return true;
            if (desc == Util.GetStringId(Murakumo, 3))
                return Bot.Hand.Count > 1 || Duel.Player == 0;
            return base.OnSelectYesNo(desc);
        }

        // Recompute the route at resolution. An Aramasa already on the field
        // needs Serpent as its rank 4 partner. A Prayers opener can instead
        // search and normal summon Kusanagi, freeing the second deck tribute.
        private int[] OpeningTributes()
        {
            if (HasLevelFour())
                return new[] { Serpent, Kusanagi, Aramasa, Saji };
            if (Used(Prayers) && !_normalUsed && !Used(Aramasa) && Live(Kusanagi)
                && Live(Serpent) && DefaultCheckWhetherBotCanSearch())
                return new[] { Aramasa, Serpent, Kusanagi, Saji };
            return new[] { Aramasa, Kusanagi, Saji, Serpent };
        }

        private IList<ClientCard> SelectRitual(int source, IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            ChainInfo link = RouteLink();
            if (hint == HintMsg.SpSummon)
            {
                _ritualLink = link;
                _firstTribute = 0;
                _fromHand = source == Ritual && cards.Any(c => c.Location == CardLocation.Hand);
                if (source == Mirror && !Field(Futsu))
                    return Prefer(cards, min, max, Futsu, Murakumo, Habakiri);
                if (_fromHand && !Field(Habakiri))
                    return Prefer(cards, min, max, Habakiri, Murakumo, Futsu);
                return Field(Murakumo) ? Prefer(cards, min, max, Futsu, Habakiri, Murakumo)
                    : Prefer(cards, min, max, Murakumo, Habakiri, Futsu);
            }
            if (hint != HintMsg.Release)
                return null;
            if (min == 0 && cancelable)
                return new List<ClientCard>();

            // Group.SelectSubGroup sends one selection per material. Never pick
            // another copy of the first Mikoto while its partner is offered.
            bool handSummon = source == Ritual && ((_ritualLink == link && _fromHand)
                || cards.Any(c => c.Location == CardLocation.Deck));
            int[] priorities = handSummon ? OpeningTributes()
                : source == Mirror ? new[] { Murakumo, Habakiri, Aramasa, Saji, Kusanagi, Serpent, Futsu }
                : new[] { Habakiri, Aramasa, Kusanagi, Serpent, Saji, Murakumo, Futsu };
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
            if (source == Aramasa || source == Manju || source == King)
            {
                if (NeedStarter())
                    return new[] { Habakiri, Futsu, Murakumo, Saji };
                if (source == Manju && !Hand(Ritual) && !Field(Habakiri))
                    return new[] { Ritual, Habakiri, Murakumo, Futsu };
                if (source == Aramasa && !_normalUsed && Used(Prayers) && !Hand(Kusanagi)
                    && Grave(Ritual) && !Hand(Ritual))
                    return new[] { Kusanagi, Futsu, Habakiri };
                if (!Hand(Futsu) && !Field(Futsu))
                    return new[] { Futsu, Habakiri, Murakumo, Saji };
                return new[] { Murakumo, Habakiri, Saji, Aramasa };
            }
            if (source == Kusanagi)
                return Hand(Ritual) ? new[] { Prayers, Purification, Mirror, Ritual, Aramasa }
                    : new[] { Ritual, Prayers, Mirror, Purification, Aramasa };
            if (source == Saji && !Hand(Ritual) && (Hand(Habakiri) || Hand(Futsu) || Hand(Murakumo)
                || (Field(Saji) && Bot.Hand.Any(c => c.IsCode(Saji, Serpent, Kusanagi, Aramasa)))))
                return new[] { Ritual, Mirror, Prayers, Purification };
            if (source == Habakiri && HoldExtraDeck() && !Bot.HasInHandOrInSpellZone(Purification))
                return new[] { Purification, Mirror, Prayers, Ritual };
            if (source == Habakiri && !Hand(Mirror) && !Field(Futsu))
                return new[] { Mirror, Prayers, Purification, Ritual };
            if (source == Habakiri && Hand(Mirror) && !Hand(Futsu) && !Field(Futsu) && !Grave(Futsu))
                return new[] { Futsu, Purification, Prayers, Ritual };
            if ((source == Murakumo || source == Saji) && !Used(Prayers) && !Hand(Prayers))
                return new[] { Prayers, Purification, Ritual, Mirror };
            if (!Bot.HasInHandOrInSpellZone(Purification))
                return new[] { Purification, Prayers, Ritual, Mirror, Aramasa };
            return new[] { Ritual, Aramasa, Prayers, Mirror, Kusanagi, Saji };
        }

        private IList<ClientCard> SelectPrayers(IList<ClientCard> cards, int min, int max, int hint)
        {
            if (hint == HintMsg.Release)
                return Prefer(cards.Where(c => c.Location == CardLocation.MonsterZone).ToList(), min, max, Futsu)
                    ?? Prefer(cards, min, max, Futsu, Habakiri, Murakumo, Aramasa, Kusanagi, Saji);
            if (hint == HintMsg.SpSummon)
            {
                if (Duel.Player == 1)
                    return Prefer(cards, min, max, Murakumo, Futsu, Habakiri, Saji);
                return _normalUsed ? Prefer(cards, min, max, Saji, Kusanagi, Aramasa)
                    : Prefer(cards, min, max, Kusanagi, Saji, Aramasa);
            }
            if (hint != HintMsg.AddToHand)
                return null;
            if (NeedStarter())
                return Prefer(cards, min, max, Habakiri, Aramasa, Saji);
            if (NeedSaji())
                return Prefer(cards, min, max, Saji, Kusanagi, Aramasa);
            if (!Field(Futsu) && !Grave(Futsu) && Hand(Mirror))
                return Prefer(cards, min, max, Futsu, Aramasa, Habakiri);
            if (!Hand(Ritual) && Grave(Ritual) && !_normalUsed && !Used(Kusanagi))
                return Prefer(cards, min, max, Kusanagi, Aramasa, Saji);
            return !_normalUsed && !Hand(Aramasa) ? Prefer(cards, min, max, Aramasa, Habakiri, Saji)
                : Prefer(cards, min, max, Habakiri, Aramasa, Saji, Kusanagi);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            switch (source)
            {
                case Ritual:
                case Mirror:
                    return SelectRitual(source, cards, min, max, hint, cancelable);
                case Prayers:
                    return SelectPrayers(cards, min, max, hint);
                case Habakiri:
                    if (hint == HintMsg.SpSummon || hint == HintMsg.Release)
                    {
                        if (!DefaultCheckWhetherBotCanSearch() && !Used(Kusanagi))
                            return Prefer(cards, min, max, Kusanagi, Saji, Aramasa);
                        return Used(Saji) ? Prefer(cards, min, max, Aramasa, Kusanagi, Saji, Serpent)
                            : Prefer(cards, min, max, Saji, Aramasa, Kusanagi, Serpent);
                    }
                    break;
                case Purification:
                    if (cards.All(c => c.Location == CardLocation.MonsterZone))
                        return Prefer(cards, min, max, Used(Habakiri) ? Murakumo : Habakiri,
                            Aramasa, Saji, Kusanagi, Serpent, Murakumo, Habakiri, Futsu);
                    return Prefer(cards, min, max, Murakumo, Futsu, Habakiri, Saji, Aramasa, Kusanagi);
                case Futsu:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, Murakumo, Habakiri, Saji, Aramasa, Kusanagi, King);
                    break;
                case Granite:
                case King:
                case PhotonLord:
                    if (cards.All(c => c.Location == CardLocation.Overlay))
                        return Prefer(cards, min, max, Murakumo, Aramasa, Kusanagi, Manju, Saji, Serpent, Habakiri);
                    if (source == Granite)
                        return Prefer(cards, min, max, Nibiru);
                    break;
                case Masquerena:
                    if (hint == HintMsg.SpSummon)
                        return Prefer(cards, min, max, LittleKnight);
                    break;
                case LittleKnight:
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
                        return Prefer(cards, min, max, LittleKnight, Saji, Aramasa, Kusanagi, Habakiri, Murakumo, Futsu);
                    }
                    break;
            }
            if (hint == HintMsg.AddToHand && (source == Habakiri || source == Futsu || source == Murakumo
                || source == Aramasa || source == Manju || source == King || source == Kusanagi || source == Saji))
                return Prefer(cards, min, max, SearchOrder(source));
            return null;
        }

        public override IList<ClientCard> OnSelectLinkMaterial(IList<ClientCard> cards, int min, int max)
        {
            // Masquerena itself can be preselected by the core.
            if (Duel.Player == 1 && Field(Masquerena))
                return Prefer(cards, min, max, Masquerena, Saji, Aramasa, Kusanagi, Serpent,
                    King, Granite, Murakumo, Habakiri, PhotonLord, Futsu);
            return base.OnSelectLinkMaterial(cards, min, max);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == 27204312 || cardId == PhotonLord || cardId == Saji
                || (cardId == Futsu && !BeforeBattle()) || (cardId == Kusanagi && Duel.Player == 1))
                && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }
    }
}
