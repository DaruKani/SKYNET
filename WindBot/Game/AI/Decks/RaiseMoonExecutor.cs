using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("RaiseMoon", "AI_RaiseMoon")]
    public class RaiseMoonExecutor : DefaultExecutor
    {
        public class CardId
        {
            // Monsters
            public const int Nibiru = 27204311; // Nibiru, the Primal Being
            public const int Sharna = 74212164; // Sharna, the Blade of Raise Moon
            public const int Kulshe = 10611873; // Kulshe, the Beacon of Raise Moon
            public const int Cielo = 75934716; // Cielo, the Veil of Raise Moon
            public const int Carol = 11333460; // Carol, the Elegance of Raise Moon
            public const int Lapi = 47828069; // Lapi, the Wings of Raise Moon
            public const int Squeeze = 47605577; // Squeeze, the New Moon of Raise Moon
            public const int AshBlossom = 14558127; // Ash Blossom & Joyous Spring
            public const int GhostOgre = 59438930; // Ghost Ogre & Snow Rabbit
            public const int Veiler = 97268402; // Effect Veiler
            public const int WhitePhantomBeast = 30397786; // Blue-Eyes White Dragon, the White Phantom Beast (Overframe 30397787)

            // Spell Cards
            public const int PotOfDesires = 35261759; // Pot of Desires
            public const int SacredSwordOfSevenStars = 45725480; // Sacred Sword of Seven Stars
            public const int FoolishBurialGoods = 35726888; // Foolish Burial Goods
            public const int Stars = 46983930; // Stars of Raise Moon
            public const int FallenVirtuous = 30271097; // The Fallen & The Virtuous
            public const int City = 72978038; // Raise Moon - The City that Never Sleeps

            // Trap Cards
            public const int BrightLights = 9362643; // The Bright Lights of Raise Moon

            // Extra Deck
            public const int Albion = 87746184; // Albion the Branded Dragon
            public const int Ecclesia = 78397661; // Ecclesia and the Dark Dragon
            public const int Zeus = 90448279; // Divine Arsenal AA-ZEUS - Sky Thunder
            public const int PhotonHowling = 28331069; // Neo Galaxy-Eyes Photon Dragon - Photon Howling (Overframe 28331070)
            public const int FullArmor = 39030163; // Galaxy-Eyes Full Armor Photon Dragon
            public const int Irisfil = 64626565; // Dark Ceruvim Irisfil
            public const int AriseHeart = 48626373; // Kashtira Arise-Heart
            public const int Ptolemy = 6195332; // Exstellarknight Constellar Ptolemy Ω7
            public const int Gradielle = 92015800; // Number 76: Harmonizer Gradielle
            public const int NoMoreBets = 73090586; // Cielo, the Night Sky of Raise Moon - No More Bets!
            public const int Jackpot = 9484285; // Squeeze, the Full Moon of Raise Moon - JACKPOT!

            // Other card references
            public const int Purulia = 84192580; // Mulcharmy Purulia
            public const int MaxxC = 23434538; // Maxx "C"
        }

        private static readonly int[] MoonMonsters =
        {
            CardId.Sharna, CardId.Kulshe, CardId.Cielo, CardId.Carol, CardId.Lapi, CardId.Squeeze
        };

        // Usage limits and resolution effects have different lifetimes. An
        // interrupted draw spends the activation but never applies its lock.
        private readonly HashSet<int> _stackedNames = new HashSet<int>();
        private readonly HashSet<ClientCard> _usedXyz = new HashSet<ClientCard>();
        private bool _maxxC;
        private bool _lightXyzOnly;
        private bool _continuousSqueeze;
        private bool _usedSqueeze;
        private bool _usedLightsDraw;
        private int _puruliaCount;
        private int _rankSevenUntil;
        private int _knownTop;
        private int _carolRefusedAt = -1;
        private bool _carolSummon;
        private bool _cityReturnTop;
        private bool _squeezeSearchMode;
        private bool _reviveWithFallen;
        private readonly Dictionary<ClientCard, int> _lightsSummons = new Dictionary<ClientCard, int>();
        private int _nibiruPower;
        private ClientCard _spentCielo;
        private ClientCard _dodgeTarget;
        private bool _sentAlbion;

        public RaiseMoonExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            // Reserve real removal for threats that the search replacement
            // cannot answer. Resolve hand triggers before spending a draw.
            AddExecutor(ExecutorType.Activate, CardId.NoMoreBets, NoMoreBetsEffect);
            AddExecutor(ExecutorType.Activate, CardId.Jackpot, JackpotEffect);
            AddExecutor(ExecutorType.Activate, CardId.WhitePhantomBeast, WhitePhantomBeastEffect);
            AddExecutor(ExecutorType.Activate, CardId.AshBlossom, AshEffect);
            AddExecutor(ExecutorType.Activate, CardId.Veiler, VeilerEffect);
            AddExecutor(ExecutorType.Activate, CardId.GhostOgre, OgreEffect);
            AddExecutor(ExecutorType.Activate, CardId.Nibiru, NibiruEffect);
            AddExecutor(ExecutorType.Activate, CardId.AriseHeart, AriseHeartEffect);
            AddExecutor(ExecutorType.Activate, CardId.Ptolemy, PtolemyEffect);
            AddExecutor(ExecutorType.Activate, CardId.Gradielle, GradielleEffect);
            AddExecutor(ExecutorType.Activate, CardId.Zeus, ZeusEffect);
            AddExecutor(ExecutorType.Activate, CardId.Albion, AlbionEffect);
            AddExecutor(ExecutorType.Activate, CardId.Ecclesia, EcclesiaEffect);
            AddExecutor(ExecutorType.Activate, CardId.FallenVirtuous, FallenEffect);
            AddExecutor(ExecutorType.Activate, CardId.BrightLights, BrightLightsEffect);

            // Thin the deck before placing a known card on top. Resolve Stars
            // in the grave before a second copy can bury that card.
            AddExecutor(ExecutorType.Activate, CardId.PotOfDesires, DesiresBeforeStars);
            AddExecutor(ExecutorType.Activate, CardId.FoolishBurialGoods, BurialEffect);
            AddExecutor(ExecutorType.Summon, CardId.Carol, () => _knownTop != 0 && SummonCarol());
            AddExecutor(ExecutorType.Activate, CardId.Stars, StarsDraw);
            AddExecutor(ExecutorType.Activate, CardId.Stars, StarsStack);
            AddExecutor(ExecutorType.Activate, CardId.Sharna, ReturnOrDraw);
            AddExecutor(ExecutorType.Activate, CardId.Kulshe, ReturnOrDraw);
            AddExecutor(ExecutorType.Activate, CardId.SacredSwordOfSevenStars, SevenStarsDraw);
            AddExecutor(ExecutorType.Activate, CardId.Cielo, CieloEffect);
            AddExecutor(ExecutorType.Activate, CardId.Carol, CarolEffect);
            AddExecutor(ExecutorType.Activate, CardId.Lapi, LapiEffect);
            AddExecutor(ExecutorType.Activate, CardId.City, CityEffect);
            AddExecutor(ExecutorType.Summon, CardId.Carol, SummonCarol);
            AddExecutor(ExecutorType.Activate, CardId.Squeeze, SqueezeEffect);

            // Recheck the zone and material requirements after each draw.
            // Carol and Lapi can lock the Extra Deck to LIGHT Xyz monsters.
            AddExecutor(ExecutorType.SpSummon, CardId.AriseHeart, SummonAriseHeart);
            AddExecutor(ExecutorType.SpSummon, CardId.NoMoreBets, SummonNoMoreBets);
            AddExecutor(ExecutorType.SpSummon, CardId.Ptolemy, SummonPtolemy);
            AddExecutor(ExecutorType.SpSummon, CardId.Jackpot, SummonJackpot);
            AddExecutor(ExecutorType.SpSummon, CardId.Gradielle, SummonGradielle);
            AddExecutor(ExecutorType.Activate, CardId.Irisfil, () => OnField() && Ready());
            AddExecutor(ExecutorType.SpSummon, CardId.Irisfil, SummonIrisfil);
            AddExecutor(ExecutorType.SpSummon, CardId.PhotonHowling, SummonHowling);
            AddExecutor(ExecutorType.Activate, CardId.PhotonHowling, HowlingEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.FullArmor, SummonFullArmor);
            AddExecutor(ExecutorType.Activate, CardId.FullArmor, FullArmorEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Zeus, SummonZeus);

            AddExecutor(ExecutorType.SpellSet, CardId.BrightLights, SetLights);
            AddExecutor(ExecutorType.SpellSet, CardId.FallenVirtuous, SetFallen);
            AddExecutor(ExecutorType.MonsterSet, CardId.GhostOgre, SetShield);
            AddExecutor(ExecutorType.MonsterSet, CardId.Veiler, SetShield);
            AddExecutor(ExecutorType.MonsterSet, CardId.AshBlossom, SetShield);
            AddExecutor(ExecutorType.Repos, Reposition);
        }

        private bool OnField()
        {
            return Card.Location == CardLocation.MonsterZone;
        }

        private bool Ready()
        {
            return !DefaultCheckWhetherCardIsNegated(Card) &&
                (!(Card.IsSpell() || Card.IsTrap()) || Card.Location == CardLocation.Grave ||
                    !DefaultCheckWhetherSpellActivateWillBeNegated(Card));
        }

        private bool Effect(int index)
        {
            return ActivateDescription == Util.GetStringId(Card.Id, index);
        }

        private bool OwnTurn { get { return Duel.Player == 0; } }
        private bool OpenChain { get { return Duel.CurrentChain.Count == 0; } }
        private bool OpponentLink { get { return !OpenChain && Duel.LastChainPlayer == 1; } }
        private bool CanDraw { get { return Bot.Deck.Count > 1 && DefaultCheckWhetherBotCanDraw(); } }
        private bool CanAttack { get { return OwnTurn && Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1; } }
        private int FreeZones { get { return Bot.MonsterZone.Take(5).Count(c => c == null); } }
        private bool ExtraZoneOpen { get { return (Util.GetBotAvailZonesFromExtraDeck(CardType.Xyz) & Zones.ExtraMonsterZones) != 0; } }
        private bool HasBets { get { return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.NoMoreBets)); } }
        private bool ProtectedBets { get { return Bot.MonsterZone.Skip(5).Any(c => c != null && c.IsCode(CardId.NoMoreBets) && c.IsFaceup()); } }
        private bool HasJackpot { get { return Bot.HasInMonstersZone(CardId.Jackpot, faceUp: true); } }
        private bool DrawPenalty { get { return OwnTurn && (_maxxC || _puruliaCount > 0); } }
        private bool SaveForOpponent { get { return DrawPenalty && Bot.HasInHandOrInSpellZone(CardId.BrightLights); } }
        private bool HoldStack { get { return DrawPenalty && _knownTop != 0 && (SaveForOpponent || ProtectedBets); } }
        private bool RankSevenOnly { get { return _rankSevenUntil > 0 && Duel.Turn <= _rankSevenUntil; } }

        private bool StopHandSummons()
        {
            return FreeZones == 0 || (DrawPenalty && (SaveForOpponent || _puruliaCount > 1 ||
                ProtectedBets || LevelSevens().Count >= 2 || (_maxxC && Bot.GetMonsterCount() == 0 && Bot.HasInHand(CardId.Carol))));
        }

        private bool EnemyDeployed()
        {
            return Enemy.GetMonsterCount() > 0 || Enemy.GetSpells().Any(c => c.IsFaceup());
        }

        private bool Threatened()
        {
            if (!OpponentLink)
                return false;
            ClientCard last = Duel.GetCurrentChainCard();
            return Util.IsChainTarget(Card) || last.IsCode(53129443, 12580477, 53582587, CardId.Zeus) ||
                (Card.Location == CardLocation.SpellZone && last.IsCode(18144506, 19613556));
        }

        private bool IsSearch()
        {
            if (!OpponentLink)
                return false;
            ClientCard last = Duel.GetCurrentChainCard();
            return last.IsCode(31562086, 8240199, 32807846, 73628505, 7044562, 80326401) ||
                ScriptHints.Searches(last.Id);
        }

        private bool CanSet(int id)
        {
            return Bot.GetSpellCountWithoutField() < 5 && !Bot.HasInSpellZone(id) &&
                (!CanAttack || !Bot.HasAttackingMonster());
        }

        private bool SetLights()
        {
            return CanSet(CardId.BrightLights) && (Bot.HasInExtra(CardId.NoMoreBets) || Bot.HasInExtra(CardId.Jackpot));
        }

        private bool SetFallen()
        {
            return CanSet(CardId.FallenVirtuous) && (CanSendExtraCost() || Bot.HasInGraveyard(CardId.Ecclesia));
        }

        private bool SetShield()
        {
            return Bot.GetMonsterCount() == 0 && !Bot.HasInHandOrInSpellZone(CardId.BrightLights) &&
                !Bot.HasInHand(CardId.Carol) && Bot.LifePoints <= 3000 && Bot.Hand.Count > 1;
        }

        // Keep the normal summon available if the server offered a tribute
        // procedure instead. Retry only after the number of bodies changes.
        private bool SummonCarol()
        {
            if (FreeZones == 0 || _carolRefusedAt == Bot.GetMonsterCount() ||
                (DrawPenalty && (ProtectedBets || LevelSevens().Count >= 2)))
                return false;
            _carolSummon = true;
            return true;
        }

        private bool DrawWindow()
        {
            // A draw in the middle of a chain can miss the optional "when
            // drawn" summon. Cash a threatened effect before it disappears.
            return CanDraw && (Threatened() || (OpenChain && !HoldStack && (OwnTurn || EnemyDeployed())));
        }

        private bool ReturnOrDraw()
        {
            if (!Ready())
                return false;
            bool sharna = Card.IsCode(CardId.Sharna);
            bool target = sharna ? Enemy.GetMonsterCount() > 0 : Enemy.GetSpellCount() > 0;
            if (OnField())
                return target;
            if (Card.Location != CardLocation.Hand)
                return false;
            if (Effect(0) || (ActivateDescription == -1 && AI.SelectingEffectYn))
                return !StopHandSummons() && (OwnTurn || target || HasJackpot);
            return DrawWindow() && !SaveForOpponent;
        }

        private bool CieloEffect()
        {
            if (!Ready())
                return false;
            if (OnField())
                return DrawWindow();
            if (Card.Location != CardLocation.Hand || StopHandSummons())
                return false;
            if (Effect(1) && Bot.HasInHand(CardId.City) &&
                !Bot.HasInSpellZone(CardId.City) && Bot.GetSpellCountWithoutField() < 5)
                return false;
            if (Effect(1))
                return Bot.Hand.Any(c => c != Card && !c.IsCode(CardId.Carol)) ||
                    Bot.Hand.Count(c => c.IsCode(CardId.Carol)) > 1 ||
                    (Bot.Hand.Any(c => c != Card) && LevelSevens().Count == 1);
            return true;
        }

        private bool CarolEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return !StopHandSummons();
            return OnField() && CanDraw && !HoldStack;
        }

        private bool LapiEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return !StopHandSummons();
            if (!OnField())
                return false;
            if (Effect(1) || (ActivateDescription == -1 && AI.SelectingEffectYn))
                return CanDraw && !HoldStack;
            if (OwnTurn || LevelSevens().Count < 2)
                return false;
            if (!ProtectedBets && ExtraZoneOpen && Bot.HasInExtra(CardId.NoMoreBets) && (IsSearch() || Threatened()))
                return true;
            if (!OpenChain && !Threatened())
                return false;
            return Threatened() || (EnemyDeployed() && (Enemy.GetFieldCount() >= 2 ||
                Duel.Phase == DuelPhase.BattleStart || Duel.Phase == DuelPhase.End));
        }

        private bool BurialEffect()
        {
            return Ready() && CanDraw && _knownTop == 0 &&
                ((Bot.HasInDeck(CardId.BrightLights) && !_usedLightsDraw && !Bot.HasInGraveyard(CardId.BrightLights))
                || (Bot.HasInDeck(CardId.Stars) && HasBets));
        }

        private bool StarsStack()
        {
            return Card.Location != CardLocation.Grave && Ready() && CanDraw && _knownTop == 0;
        }

        private bool StarsDraw()
        {
            if (Card.Location != CardLocation.Grave || !Ready() || !CanDraw || HoldStack)
                return false;
            // Spend a free draw before giving the other player a card.
            if (!HasBets && _knownTop != 0 && Duel.MainPhase.ActivableCards.Any(c =>
                (c.Location == CardLocation.MonsterZone && c.IsCode(CardId.Cielo)) ||
                (c.Location == CardLocation.Grave && c.IsCode(CardId.BrightLights))))
                return false;
            // Wait for the one-sided draw if the Xyz pair is already present.
            return HasBets || (!SaveForOpponent && !(ExtraZoneOpen && LevelSevens().Count >= 2 &&
                Bot.HasInExtra(CardId.NoMoreBets)) && (_knownTop != 0 || !Bot.HasInHand(CardId.Stars)));
        }

        private ClientCard StackChoice(IList<ClientCard> cards)
        {
            var names = new List<int>();
            if (HasBets || HasJackpot || DrawPenalty || Enemy.GetFieldCount() > 0)
            {
                if (Enemy.GetSpellCount() > 0)
                    names.Add(CardId.Kulshe);
                if (Enemy.GetMonsterCount() > 0)
                    names.Add(CardId.Sharna);
                if (HasBets && !Bot.HasInHandOrInSpellZone(CardId.BrightLights))
                    names.Add(CardId.BrightLights);
                if (DrawPenalty && SaveForOpponent)
                    names.Add(CardId.Lapi);
            }
            if (!Bot.HasInMonstersZone(CardId.Cielo))
                names.Add(CardId.Cielo);
            names.AddRange(new[] { CardId.Carol, CardId.Lapi, CardId.Cielo, CardId.Sharna, CardId.Kulshe,
                CardId.BrightLights, CardId.Squeeze, CardId.City });
            foreach (int name in names)
            {
                if (_stackedNames.Contains(name))
                    continue;
                ClientCard pick = cards.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.Deck && c.IsCode(name));
                if (pick != null)
                    return pick;
            }
            return null;
        }

        private bool CityEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Bot.SpellZone.Any(c => c != null && c != Card && c.IsFaceup() && c.IsCode(CardId.City));
            if (Effect(3))
                return true;
            if (!CanDraw)
                return false;
            if (HasBets)
                return !HoldStack;
            if (ExtraZoneOpen && LevelSevens().Count >= 2 && Bot.HasInExtra(CardId.NoMoreBets))
                return false;
            return Bot.Hand.Any(c => !c.IsCode(CardId.Carol) && (!HoldStack || CanDrawSummon(c)));
        }

        private bool CanDrawSummon(ClientCard c)
        {
            return c.IsCode(CardId.Lapi, CardId.Cielo, CardId.Carol, CardId.Sharna, CardId.Kulshe) && !StopHandSummons();
        }

        private int HandValue(ClientCard c)
        {
            if (c.Location != CardLocation.Hand)
                return 100;
            if (Bot.Hand.Count(other => other.IsCode(c.Id)) > 1)
                return 0;
            if (c.IsCode(CardId.City) && Bot.HasInSpellZone(CardId.City))
                return 1;
            if (c.IsCode(CardId.Lapi) && !Bot.HasInHandOrInSpellZone(CardId.City))
                return 2;
            if (c.IsCode(CardId.BrightLights, CardId.Carol, CardId.Stars))
                return 20;
            if (c.IsCode(CardId.Sharna, CardId.Kulshe, CardId.Squeeze, CardId.Cielo))
                return 15;
            return 5;
        }

        private ClientCard CityReturn(IList<ClientCard> cards)
        {
            var hand = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Hand).ToList();
            ClientCard summon = hand.Where(CanDrawSummon)
                .OrderByDescending(c => c.IsCode(CardId.Sharna) && Enemy.GetMonsterCount() > 0)
                .ThenByDescending(c => c.IsCode(CardId.Kulshe) && Enemy.GetSpellCount() > 0)
                .ThenByDescending(c => c.IsCode(CardId.Lapi))
                .ThenByDescending(c => c.IsCode(CardId.Cielo))
                .ThenByDescending(c => c.IsCode(CardId.Carol) && Bot.GetMonsterCount() > 0)
                .FirstOrDefault(c => !c.IsCode(CardId.Carol) || Bot.GetMonsterCount() > 0 || hand.Count == 1);
            _cityReturnTop = summon != null;
            return summon ?? hand.OrderBy(HandValue).FirstOrDefault();
        }

        private bool SqueezeEffect()
        {
            if (Card.Location != CardLocation.Hand || !Ready() || !CanDraw || _usedSqueeze || HoldStack)
                return false;
            // Keep the second copy for the other turn, even though Lua tracks
            // the two modes separately. Do not trade away a live replacement.
            if (OpponentLink && !OwnTurn && IsSearch() && (!ProtectedBets || Bot.Hand.Count <= 2))
            {
                _squeezeSearchMode = true;
                return true;
            }
            if (!OpenChain || SaveForOpponent)
                return false;
            if (!OwnTurn && Duel.Phase != DuelPhase.End && (Duel.Turn == 1 || !EnemyDeployed()))
                return false;
            _squeezeSearchMode = false;
            return true;
        }

        private bool DesiresBeforeStars()
        {
            return DefaultPotOfDesires() && CanDraw && Ready() && _knownTop == 0 && !DrawPenalty;
        }

        private bool SevenStarsDraw()
        {
            if (!CanDraw || !Ready() || Bot.Deck.Count < 4 || HoldStack)
                return false;

            var bodies = LevelSevens();
            ClientCard cost = Bot.Hand.FirstOrDefault(c => c.IsCode(MoonMonsters) && Bot.Hand.Count(h => h.IsCode(c.Id)) > 1);
            if (cost == null && (bodies.Count > 2 || bodies.Count == 1 || HasBets))
                cost = bodies.FirstOrDefault(c => c.IsDisabled() || (c == _spentCielo && (bodies.Count > 2 || HasBets)));
            if (cost == null && !Bot.HasInHandOrInSpellZone(CardId.City))
                cost = Bot.Hand.FirstOrDefault(c => c.IsCode(CardId.Lapi));
            if (cost == null)
                return false;
            AI.SelectCard(cost);
            return true;
        }

        private bool WhitePhantomBeastEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand)
                return FreeZones > 0 && (OwnTurn || Enemy.GetMonsterCount() > 0);
            if (!OnField())
                return false;
            if (Effect(2))
            {
                if (!OpponentLink || !Util.IsChainTarget(Card) || Bot.Hand.Count == 0)
                    return false;
                AI.SelectCard(Bot.Hand.OrderByDescending(c => c.IsCode(CardId.BrightLights)).ThenBy(HandValue).First());
                return true;
            }
            if (!Effect(1) && !(ActivateDescription == -1 && Duel.LastSummonedCards.Contains(Card)))
                return false;
            var enemies = Enemy.GetMonsters();
            // The wipe prevents direct attacks with the rest of the board.
            return enemies.Count > 0 && !(CanAttack && enemies.Count == 1 && enemies[0].IsFaceup() &&
                enemies[0].IsAttack() && Card.IsAttack() && Card.Attack > enemies[0].Attack &&
                Enemy.LifePoints > Card.Attack && TotalAttack() - enemies[0].Attack >= Enemy.LifePoints);
        }

        private bool BrightLightsEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
            {
                if (!CanDraw || HoldStack || _usedLightsDraw || !OpenChain)
                    return false;
                if (OwnTurn && _knownTop == 0 && Bot.HasInHand(CardId.Stars))
                    return false;
                return OwnTurn || EnemyDeployed() || (Duel.Phase == DuelPhase.End && Bot.HasInSpellZone(CardId.City));
            }
            if (Card.Location != CardLocation.SpellZone || (OwnTurn && SaveForOpponent && !Threatened()))
                return false;
            bool emergency = Threatened();
            bool search = IsSearch();
            bool handSummon = OpponentLink && ScriptHints.SummonsFromHand(Duel.GetCurrentChainCard().Id);
            bool bets = ExtraZoneOpen && !ProtectedBets && Bot.HasInExtra(CardId.NoMoreBets);
            bool jackpot = !HasJackpot && FreeZones > 0 && Bot.HasInExtra(CardId.Jackpot);
            if (!emergency && Duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 0 && link.IsActivateCode(CardId.BrightLights)))
                return false;
            if (bets && (emergency || search || (!OwnTurn && OpenChain && Enemy.GetFieldCount() > 0)))
                _lightsSummons[Card] = CardId.NoMoreBets;
            else if (jackpot && (emergency || handSummon || (OpenChain && ProtectedBets && EnemyDeployed() &&
                (Bot.HasInHand(CardId.Sharna) || Bot.HasInHand(CardId.Kulshe) || CanAttack))))
                _lightsSummons[Card] = CardId.Jackpot;
            else
                return false;
            return true;
        }

        private bool NoMoreBetsEffect()
        {
            if (Card.Location == CardLocation.Grave || Effect(3))
                return CanDraw;
            if (!OnField() || !Ready() || !ProtectedBets)
                return false;
            if (Effect(1))
            {
                // The replacement is offered while the opponent's link is
                // resolving. Leave a search intact if Squeeze is drawing off it.
                return !_continuousSqueeze && !Duel.IsCurrentSolvingChainNegated() &&
                    !Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(CardId.AshBlossom, CardId.Veiler));
            }
            return Effect(2) && Card.HasXyzMaterial(1) && OpenChain && DrawWindow();
        }

        private bool JackpotEffect()
        {
            if (!OnField() || !Ready())
                return false;
            if (Effect(2))
                return true; // Optional attachment spends no material.
            return Card.HasXyzMaterial(1) && Unreserved(Enemy.GetMonsters().Concat(Enemy.GetSpells())).Any() &&
                !(CanClimb() && LadderDamage() >= Enemy.LifePoints && !_usedXyz.Contains(Card));
        }

        private int MaterialPriority(ClientCard c)
        {
            if (c.IsDisabled())
                return 0;
            if (c.IsCode(CardId.Lapi))
                return 3;
            return c.IsCode(CardId.Cielo) && c != _spentCielo ? 2 : 1;
        }

        private List<ClientCard> LevelSevens()
        {
            return Bot.GetFaceupMonsters().Where(c => c.Level == 7 && !c.HasType(CardType.Xyz))
                .OrderBy(MaterialPriority).ToList();
        }

        private bool UseSevens(int count, bool archetype = false)
        {
            var picked = LevelSevens().Where(c => !archetype || c.HasSetcode(0x1ec) || c.IsCode(MoonMonsters))
                .Take(count).ToList();
            if (picked.Count != count)
                return false;
            AI.SelectMaterials(picked, HintMsg.XyzMaterial);
            return true;
        }

        private bool SummonAriseHeart()
        {
            // An odd-numbered own turn means we went first.
            return OwnTurn && Duel.Turn % 2 == 1 && !_lightXyzOnly && !DrawPenalty && !UrgentRemoval() &&
                !Bot.HasInMonstersZone(CardId.AriseHeart) && UseSevens(3);
        }

        private bool UrgentRemoval()
        {
            return Enemy.GetFaceupMonsters().Any(c => c.IsExtraCard() || c.Attack >= 2100 || c.IsFloodgate())
                || Enemy.GetSpellCount() >= 2 || Enemy.GetSpells().Any(c => c.IsFaceup() && c.IsFloodgate());
        }

        private bool SummonNoMoreBets()
        {
            if (!ExtraZoneOpen || ProtectedBets || (DrawPenalty && (SaveForOpponent || _maxxC)))
                return false;
            // Keep the protected EMZ body against a live multi-negate. An
            // exposed Jackpot can lose its material without clearing anything.
            bool canDodge = CanSendExtraCost() && Bot.HasInHandOrInSpellZone(CardId.FallenVirtuous);
            bool multipleNegates = !canDodge && Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled() &&
                (c.IsCode(7894706) || ScriptHints.Negates(c.Id)));
            if (!multipleNegates && UrgentRemoval() && Bot.HasInExtra(CardId.Jackpot) && !HasJackpot)
                return false;
            var pair = LevelSevens().Take(2).ToList();
            if (CanAttack && !multipleNegates && Enemy.GetMonsterCount() == 0 && FreeZones > 0 &&
                pair.Where(c => c.IsAttack()).Sum(c => c.Attack) > 2100)
                return false;
            return UseSevens(2, true);
        }

        private bool SummonPtolemy()
        {
            return !DrawPenalty && Enemy.GetMonsterCount() >= 3 && !Bot.HasInMonstersZone(CardId.Ptolemy) && UseSevens(3);
        }

        private bool SummonJackpot()
        {
            if (HasJackpot || (DrawPenalty && (_maxxC || SaveForOpponent)))
                return false;
            var pair = LevelSevens();
            if (pair.Count < 2)
                return false;
            if (CanAttack && Enemy.GetMonsterCount() == 0 && FreeZones > 0 &&
                (!CanClimb() || TotalAttack() >= Enemy.LifePoints))
                return false;
            if (!UrgentRemoval() && ProtectedBets && pair.Count == 2 && pair.Any(c => c.IsCode(CardId.Lapi)) &&
                !CanClimb() && !Bot.HasInHandOrInSpellZone(CardId.BrightLights))
                return false;
            return UseSevens(2);
        }

        private bool SummonGradielle()
        {
            return !DrawPenalty && !Bot.HasInMonstersZone(CardId.Gradielle) &&
                Enemy.Graveyard.Any(c => c.IsMonster()) && (HasJackpot || !Bot.HasInExtra(CardId.Jackpot)) && UseSevens(2);
        }

        private bool CanClimb()
        {
            return CanAttack && !RankSevenOnly && !DrawPenalty && Bot.HasInExtra(CardId.Irisfil) &&
                Bot.HasInExtra(CardId.PhotonHowling) && !Enemy.GetFaceupMonsters().Any(c => c.Attack >= 5300);
        }

        private int TotalAttack()
        {
            return Bot.GetFaceupMonsters().Where(c => c.IsAttack() && !c.Attacked).Sum(c => Math.Max(0, c.Attack));
        }

        private int LadderDamage()
        {
            if (Enemy.GetMonsters().Any(c => !c.IsFaceup() || c.IsDefense()))
                return 0;
            return 5300 + Bot.GetFaceupMonsters().Where(c => !c.IsCode(CardId.Jackpot) && c.IsAttack())
                .Sum(c => Math.Max(0, c.Attack)) - Enemy.GetMonsters().Sum(c => Math.Max(0, c.Attack));
        }

        private bool Overlay(ClientCard material)
        {
            if (material == null)
                return false;
            AI.SelectMaterials(material, HintMsg.XyzMaterial);
            return true;
        }

        private bool SummonIrisfil()
        {
            // Irisfil requires an Xyz whose field effect has not resolved.
            return CanClimb() && Overlay(Bot.GetFaceupMonsters().FirstOrDefault(c =>
                c.IsCode(CardId.Jackpot) && !_usedXyz.Contains(c)));
        }

        private bool SummonHowling()
        {
            return CanAttack && !RankSevenOnly && Overlay(Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Irisfil)));
        }

        private bool SummonFullArmor()
        {
            // Dropping from 5300 to 4800 during battle is worthwhile only
            // when the destruction will clear a blocker.
            return !RankSevenOnly && (Duel.Phase == DuelPhase.Main2 || UrgentRemoval()) &&
                DestroyTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells())) != null &&
                Overlay(Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.PhotonHowling)));
        }

        private bool SummonZeus()
        {
            if (RankSevenOnly || Bot.HasInMonstersZone(CardId.Zeus) || Duel.Phase != DuelPhase.Main2 ||
                (Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.FullArmor) && !_usedXyz.Contains(c) && c.HasXyzMaterial(1))
                && DestroyTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells())) != null))
                return false;
            ClientCard material = Bot.GetFaceupMonsters()
                .Where(c => c.HasType(CardType.Xyz) && !c.IsCode(CardId.NoMoreBets, CardId.AriseHeart)
                    && c.HasXyzMaterial(1))
                .OrderByDescending(c => c.OverlayCount).FirstOrDefault();
            return Overlay(material);
        }

        private bool AriseHeartEffect()
        {
            if (!Ready() || !OnField())
                return false;
            if (Effect(1))
                return true;
            return Card.HasXyzMaterial(3) && Enemy.GetFieldCount() > 0 &&
                (OwnTurn || OpponentLink || Threatened() || EnemyDeployed());
        }

        private bool PtolemyEffect()
        {
            return Ready() && OnField() && Card.HasXyzMaterial(1) &&
                Enemy.GetMonsters().Any(c => !c.IsFaceup() || !c.IsShouldNotBeTarget());
        }

        private bool GradielleEffect()
        {
            if (!Ready() || !OnField() || !Card.HasXyzMaterial(1) || !Enemy.Graveyard.Any(c => c.IsMonster()))
                return false;
            return (OpponentLink && (Duel.GetCurrentChainCard().Location == CardLocation.Grave ||
                Duel.ChainTargets.Any(c => c.Location == CardLocation.Grave && c.Controller == 1))) ||
                Threatened() || (OpenChain && Duel.Phase == DuelPhase.End);
        }

        private bool HowlingEffect()
        {
            // There are no Photon monsters in the Main Deck. This is the
            // quick negate, which also turns off our own exposed cards.
            return Ready() && OnField() && Card.HasXyzMaterial(3) && OpponentLink &&
                Duel.GetCurrentChainCard().IsOnField() && Bot.GetFaceupMonsters().Any(c => c != Card &&
                    c.HasType(CardType.Xyz) && !c.IsCode(CardId.NoMoreBets, CardId.AriseHeart));
        }

        private bool FullArmorEffect()
        {
            return Ready() && OnField() && (Effect(1) ? Card.EquipCards.Count > 0 :
                Card.HasXyzMaterial(1) && DestroyTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells())) != null);
        }

        private bool ZeusEffect()
        {
            if (!Ready() || !OnField())
                return false;
            if (Effect(2))
                return true;
            if (!Card.HasXyzMaterial(2) || Enemy.GetFieldCount() == 0)
                return false;
            int losses = Bot.GetMonsters().Count(c => c != Card && !(c.IsCode(CardId.NoMoreBets) && ProtectedBets))
                + Bot.GetSpellCount();
            return Threatened() || (Enemy.GetFieldCount() > losses && (OpponentLink ||
                Enemy.GetFieldCount() >= 2 || Enemy.GetFaceupMonsters().Any(c => c.IsFloodgate() || c.Attack > 3000)));
        }

        private bool CanSendExtraCost()
        {
            return (Bot.HasInExtra(CardId.Albion) || Bot.HasInExtra(CardId.Ecclesia)) &&
                !Bot.HasInMonstersZone(CardId.AriseHeart, true, false, true) &&
                !Enemy.GetFaceupMonsters().Any(c => c.IsCode(CardId.AriseHeart) && !c.IsDisabled());
        }

        private ClientCard DodgeNegation()
        {
            if (!OpponentLink || !Duel.GetCurrentChainCard().IsCode(CardId.Veiler, 10045474, 7894706))
                return null;
            // The targeted copy has to leave before the negate resolves.
            // City could prevent a Level 7 from leaving, so use only Jackpot.
            var link = Duel.CurrentChainInfo.LastOrDefault();
            var targets = link != null && link.Targets.Count > 0 ? link.Targets : Duel.ChainTargets;
            return targets.FirstOrDefault(c => c.Controller == 0 && c.IsFaceup() &&
                c.IsCode(CardId.Jackpot) && Duel.CurrentChain.Contains(c));
        }

        private ClientCard DestroyTarget(IEnumerable<ClientCard> cards)
        {
            return cards.Where(c => c != null && c.Controller == 1 && c.IsOnField() && c.IsFaceup() &&
                !c.IsShouldNotBeTarget() && (!c.IsMonster() || !ScriptHints.DestroyProtected(c.Id)))
                .OrderByDescending(c => c.IsFloodgate())
                .ThenByDescending(c => c.IsSpell() || c.IsTrap())
                .ThenByDescending(c => c.Attack).FirstOrDefault();
        }

        private bool FallenEffect()
        {
            if (!Ready())
                return false;
            ClientCard target = DestroyTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells()));
            ClientCard dodge = DodgeNegation();
            // A resolving Quick-Play Spell or Trap will still work after
            // destruction. Respond to a permanent or save the interruption.
            bool permanent = OpponentLink && Duel.GetCurrentChainCard().IsOnField() &&
                Duel.GetCurrentChainCard().HasType(CardType.Field | CardType.Continuous | CardType.Equip);
            if (CanSendExtraCost() && (dodge != null || (target != null &&
                (permanent || Threatened() || (OpenChain && (target.IsFloodgate() || target.IsExtraCard() ||
                target.Attack >= 3000 || Duel.Phase == DuelPhase.BattleStart))))))
            {
                _reviveWithFallen = false;
                _dodgeTarget = dodge;
                return true;
            }
            if (!OpenChain || !OwnTurn || FreeZones == 0 || !Bot.HasInMonstersZoneOrInGraveyard(CardId.Ecclesia) ||
                !Bot.Graveyard.Concat(Enemy.Graveyard).Any(c => c.IsMonster() && c.Attack > 0 && !c.IsCode(CardId.Ecclesia)))
                return false;
            _reviveWithFallen = true;
            return true;
        }

        private bool AlbionEffect()
        {
            return Card.Location == CardLocation.Grave && Duel.Phase == DuelPhase.End &&
                Bot.HasInDeck(CardId.FallenVirtuous) && Bot.GetSpellCountWithoutField() < 5 && Ready();
        }

        private bool EcclesiaEffect()
        {
            if (!OwnTurn || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) ||
                Card.Location != CardLocation.Grave || !Ready() || Enemy.GetFieldCount() == 0)
                return false;
            // Do not recycle this turn's Albion before it has set Fallen.
            return (Bot.HasInGraveyard(CardId.Albion) && !_sentAlbion) ||
                Bot.Banished.Any(c => c.IsFaceup() && c.IsCode(CardId.Albion));
        }

        private bool AshEffect()
        {
            return OpponentLink && !(ProtectedBets && IsSearch() && !_continuousSqueeze)
                && DefaultAshBlossomAndJoyousSpring();
        }

        private bool VeilerEffect()
        {
            if (!OpponentLink || !Ready() || (ProtectedBets && IsSearch() && !_continuousSqueeze))
                return false;
            ClientCard last = Duel.GetCurrentChainCard();
            if (last.Location != CardLocation.MonsterZone || !last.IsFaceup() || last.IsDisabled() ||
                last.IsShouldNotBeTarget() || last.IsShouldNotBeMonsterTarget())
                return false;
            AI.SelectCard(last);
            return true;
        }

        private bool OgreEffect()
        {
            if (!OpponentLink)
                return false;
            ClientCard last = Duel.GetCurrentChainCard();
            return last.IsOnField() && last.IsFaceup() && (!last.IsMonster() || !ScriptHints.DestroyProtected(last.Id)) &&
                DefaultGhostOgreAndSnowRabbit();
        }

        private bool NibiruEffect()
        {
            if (!Ready() || Card.Location != CardLocation.Hand || (!OpenChain && !OpponentLink))
                return false;
            var enemies = Enemy.GetFaceupMonsters();
            var own = Bot.GetFaceupMonsters().Where(c => !(c.IsCode(CardId.NoMoreBets) && ProtectedBets)).ToList();
            if (enemies.Count < 2 || enemies.Count <= own.Count ||
                (enemies.Count < 3 && !enemies.Any(c => c.IsExtraCard() || c.Attack >= 2500)))
                return false;
            _nibiruPower = enemies.Concat(own).Sum(c => Math.Max(0, c.Data == null ? c.Attack : c.Data.Attack));
            return true;
        }

        private IEnumerable<ClientCard> Unreserved(IEnumerable<ClientCard> cards)
        {
            // Sharna and Kulshe target at activation. Giving Jackpot the same
            // sole target wastes a material and its once-per-turn removal.
            var reserved = Duel.CurrentChainInfo.Where(link => link.ActivatePlayer == 0 &&
                link.IsActivateCode(CardId.Sharna, CardId.Kulshe)).SelectMany(link => link.Targets);
            return cards.Except(reserved);
        }

        private static int ThreatValue(ClientCard c)
        {
            if (!c.IsFaceup())
                return c.Location == CardLocation.MonsterZone ? 1100 : 2100;
            if (c.IsFloodgate())
                return 12000;
            if (c.Location != CardLocation.MonsterZone)
                return c.HasType(CardType.Field) || c.HasType(CardType.Continuous) ? 3400 : 1300;
            return 1800 + Math.Max(0, c.Attack) + (c.IsExtraCard() ? 800 : 0);
        }

        private ClientCard ChooseXyz(IEnumerable<ClientCard> cards, bool lights)
        {
            var extra = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.Extra).ToList();
            bool canBets = ExtraZoneOpen && !ProtectedBets;
            int planned;
            bool needBets = lights ? !_lightsSummons.TryGetValue(Duel.GetCurrentSolvingChainCard(), out planned) ||
                planned == CardId.NoMoreBets : !EnemyDeployed() ||
                Duel.CurrentChainInfo.Take(Math.Max(0, Duel.SolvingChainIndex - 1)).Any(link => link.ActivatePlayer == 1 &&
                    (link.IsActivateCode(31562086) || ScriptHints.Searches(link.ActivateId)));
            var order = new List<int>();
            if (canBets && needBets)
                order.Add(CardId.NoMoreBets);
            if (!lights && Enemy.GetMonsterCount() >= 3)
                order.Add(CardId.Ptolemy);
            if (!lights && Enemy.Graveyard.Count(c => c.IsMonster()) >= 4)
                order.Add(CardId.Gradielle);
            if (!HasJackpot)
                order.Add(CardId.Jackpot);
            if (canBets)
                order.Add(CardId.NoMoreBets);
            if (!lights)
                order.AddRange(new[] { CardId.Gradielle, CardId.Ptolemy });
            order.Add(CardId.Jackpot);
            return order.Select(id => extra.FirstOrDefault(c => c.IsCode(id))).FirstOrDefault(c => c != null);
        }

        private IList<ClientCard> ChooseMaterials(IList<ClientCard> cards, int min, int max)
        {
            if (max == 0)
                return min == 0 ? new List<ClientCard>() : null;
            if (min <= 1)
            {
                ClientCard xyz = cards.FirstOrDefault(c => c.Location == CardLocation.MonsterZone &&
                    c.IsFaceup() && c.HasType(CardType.Xyz) && !c.IsCode(CardId.NoMoreBets));
                if (xyz != null)
                    return new[] { xyz };
            }
            int count = Math.Min(max, Math.Max(min, 2));
            List<ClientCard> choices = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone && c.Level == 7)
                .OrderBy(MaterialPriority)
                .Take(count).ToList();
            return choices.Count >= min ? choices : null;
        }

        public override IList<ClientCard> OnSelectXyzMaterial(IList<ClientCard> cards, int min, int max)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.AriseHeart) &&
                min == 1 && max == 1)
            {
                // Arise-Heart uses the summoning hint to attach exactly one
                // banished card. Neither a name nor a level is needed.
                ClientCard attach = cards.Where(c => c.Location == CardLocation.Removed)
                    .OrderByDescending(c => c.Controller == 1 && c.IsFaceup())
                    .ThenByDescending(c => c.Controller == 0 && c.IsFacedown()).FirstOrDefault();
                return attach == null ? null : new[] { attach };
            }
            return ChooseMaterials(cards, min, max);
        }

        private ClientCard ActivationChoice(ClientCard source, IList<ClientCard> cards, int hint)
        {
            if (source.IsCode(CardId.Cielo) && hint == HintMsg.ToDeck)
                return cards.Where(c => c.Controller == 0 && c != source).OrderBy(HandValue).FirstOrDefault();
            if (source.IsCode(CardId.FallenVirtuous))
            {
                if (hint == HintMsg.ToGrave)
                    return cards.FirstOrDefault(c => c.IsCode(CardId.Albion))
                        ?? cards.FirstOrDefault(c => c.IsCode(CardId.Ecclesia));
                if (hint == HintMsg.Destroy)
                    return cards.FirstOrDefault(c => c == _dodgeTarget) ?? DestroyTarget(cards);
                if (hint == HintMsg.SpSummon)
                    return cards.Where(c => c.Location == CardLocation.Grave).OrderByDescending(c => c.Attack).FirstOrDefault();
            }
            if (source.IsCode(CardId.Ecclesia) && hint == HintMsg.ToDeck)
                return cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(CardId.Albion) &&
                    (c.Location == CardLocation.Grave || c.Location == CardLocation.Removed))
                    ?? cards.Where(c => c.Controller == 1 && c.IsOnField()).OrderByDescending(ThreatValue).FirstOrDefault();
            if (source.IsCode(CardId.FullArmor) && hint == HintMsg.Destroy)
                return DestroyTarget(cards);
            if ((source.IsCode(CardId.AriseHeart) && hint == HintMsg.Remove) ||
                (source.IsCode(CardId.Sharna, CardId.Kulshe) && hint == HintMsg.ToDeck))
                return cards.Where(c => c.Controller == 1 && c.IsOnField()).OrderByDescending(ThreatValue).FirstOrDefault();
            if (source.IsCode(CardId.Gradielle) && hint == HintMsg.XyzMaterial)
                return cards.Where(c => c.Controller == 1 && c.Location == CardLocation.Grave)
                    .OrderByDescending(c => Duel.CurrentChain.Contains(c) || Duel.ChainTargets.Contains(c))
                    .ThenByDescending(c => c.Attack).FirstOrDefault();
            return null;
        }

        private ClientCard ResolutionChoice(ChainInfo link, IList<ClientCard> cards, int hint)
        {
            if (link.IsActivateCode(CardId.Stars) && hint == Util.GetStringId(CardId.Stars, 2))
            {
                ClientCard stack = StackChoice(cards);
                if (stack != null)
                {
                    _knownTop = stack.Id;
                    _stackedNames.Add(stack.Id);
                }
                return stack;
            }
            if (link.IsActivateCode(CardId.City) && hint == HintMsg.ToDeck)
                return CityReturn(cards);
            if (link.IsActivateCode(CardId.FoolishBurialGoods) && hint == HintMsg.ToGrave)
                return cards.FirstOrDefault(c => c.IsCode(CardId.BrightLights))
                    ?? cards.FirstOrDefault(c => c.IsCode(CardId.Stars));
            if (link.IsActivateCode(CardId.BrightLights, CardId.Lapi) && hint == HintMsg.SpSummon)
                return ChooseXyz(cards, link.IsActivateCode(CardId.BrightLights));
            if (link.IsActivateCode(CardId.Albion) && hint == HintMsg.OperateCard)
                return cards.FirstOrDefault(c => c.IsCode(CardId.FallenVirtuous));
            if (link.IsActivateCode(CardId.PhotonHowling) && hint == HintMsg.Release)
                return cards.Where(c => c.Controller == 0 && c != link.RelatedCard && c.HasType(CardType.Xyz))
                    .OrderBy(c => c.IsCode(CardId.NoMoreBets, CardId.AriseHeart))
                    .ThenBy(c => c.OverlayCount).ThenBy(c => c.Attack).FirstOrDefault();
            if (link.IsActivateCode(CardId.Zeus) && hint == HintMsg.XyzMaterial)
                return cards.Where(c => c.Controller == 0).OrderByDescending(c => c.IsCode(CardId.BrightLights))
                    .ThenByDescending(c => c.Location == CardLocation.Deck).FirstOrDefault();
            return null;
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (max < 1 || cards.Count < min)
                return base.OnSelectCard(cards, min, max, hint, cancelable);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            ClientCard source = Duel.GetCurrentChainCard();
            bool activating = source != null && source.Controller == 0;
            bool resolving = link != null && link.ActivatePlayer == 0;

            if (activating && source.IsCode(CardId.Jackpot, CardId.Ptolemy) && cards.All(c => c.Location == CardLocation.Overlay))
            {
                bool jackpot = source.IsCode(CardId.Jackpot);
                int demand = jackpot ? Unreserved(Enemy.GetMonsters().Concat(Enemy.GetSpells())).Count()
                    : Enemy.GetMonsters().Count(c => !c.IsFaceup() || !c.IsShouldNotBeTarget());
                if (jackpot && OwnTurn && source.OverlayCount > 1 && TotalAttack() < Enemy.LifePoints)
                    demand = Math.Min(demand, source.OverlayCount - 1);
                int count = Math.Max(min, Math.Min(max, demand));
                return cards.OrderByDescending(c => c.IsCode(CardId.BrightLights)).Take(count).ToList();
            }

            // Ptolemy targets immediately. Jackpot chooses on resolution.
            // In both cases the number is fixed by the actual overlay cost.
            if (hint == HintMsg.ToDeck && min > 0 && cards.All(c => c.Controller == 1 && c.IsOnField()) &&
                ((activating && source.IsCode(CardId.Ptolemy)) || (resolving && link.IsActivateCode(CardId.Jackpot))))
            {
                var priority = Unreserved(cards).OrderByDescending(ThreatValue);
                var selected = priority.Concat(cards.OrderByDescending(ThreatValue)).Distinct().Take(min).ToList();
                return selected.Count == min ? selected : null;
            }
            if (min == 1 && max == 1)
            {
                ClientCard picked = activating ? ActivationChoice(source, cards, hint)
                    : resolving ? ResolutionChoice(link, cards, hint) : null;
                if (picked != null)
                    return new[] { picked };
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override int OnSelectOption(IList<int> options)
        {
            int[] preferred =
            {
                Util.GetStringId(CardId.Squeeze, _squeezeSearchMode ? 1 : 2),
                Util.GetStringId(CardId.FallenVirtuous, _reviveWithFallen ? 2 : 1),
                Util.GetStringId(CardId.City, HasBets ? 2 : 1),
                Util.GetStringId(CardId.City, _cityReturnTop ? 4 : 5),
                Util.GetStringId(CardId.Stars, HasBets ? 4 : 3)
            };
            foreach (int desc in preferred)
                if (options.Contains(desc))
                    return options.IndexOf(desc);
            int noTribute = Util.GetStringId(CardId.Carol, 1);
            if (_carolSummon && options.Contains(noTribute))
                return options.IndexOf(noTribute);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Albion)
                && Bot.GetSpellCountWithoutField() < 5 && options.Contains(1153))
                return options.IndexOf(1153);
            return base.OnSelectOption(options);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.BrightLights, 2))
                return _knownTop == 0 && (_usedLightsDraw || !Bot.HasInGraveyard(CardId.BrightLights));
            return base.OnSelectYesNo(desc);
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (_carolSummon)
            {
                _carolSummon = false;
                if (cancelable || min == 0)
                {
                    _carolRefusedAt = Bot.GetMonsterCount();
                    return new List<ClientCard>();
                }
            }
            return base.OnSelectTribute(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectSum(IList<ClientCard> cards, IList<ClientCard> mandatoryCards,
            int sum, int min, int max, int hint, bool exactEqual)
        {
            if (_carolSummon)
            {
                _carolSummon = false;
                if (sum == 0 && min == 0 && mandatoryCards.Count == 0)
                    return new List<ClientCard>();
            }
            return base.OnSelectSum(cards, mandatoryCards, sum, min, max, hint, exactEqual);
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                if (cardId == CardId.Carol)
                    _carolSummon = false;
                // Reserve the EMZ for No More Bets. Return one bit even if
                // the server permits both zones.
                int mask = available & (cardId == CardId.NoMoreBets ? Zones.ExtraMonsterZones : 31);
                if (mask != 0)
                    return mask & -mask;
            }
            if (player == 0 && location == CardLocation.SpellZone)
            {
                int safe = available;
                foreach (int column in infiniteImpermanenceNegatedColumns)
                    if (column >= 0 && column < 5)
                        safe &= ~(1 << column);
                if (safe != 0 && safe != available)
                    return safe & -safe;
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            bool attack = CanAttack;
            if (cardId == CardId.Nibiru && _nibiruPower > 3000)
                attack = false;
            if (cardId == CardId.WhitePhantomBeast || cardId == CardId.PhotonHowling || cardId == CardId.FullArmor)
                attack = true;
            if (cardId == CardId.Jackpot && Enemy.GetMonsterCount() > 0 && LadderDamage() < Enemy.LifePoints)
                attack = false;
            CardPosition preferred = attack ? CardPosition.FaceUpAttack : CardPosition.FaceUpDefence;
            return positions.Contains(preferred) ? preferred : base.OnSelectPosition(cardId, positions);
        }

        private bool Reposition()
        {
            if (!OnField() || !Card.IsFaceup())
                return false;
            if (CanAttack && Card.IsDefense() && Card.Attack > 0 &&
                (Enemy.GetMonsterCount() == 0 || Enemy.GetFaceupMonsters().Any(c => c.GetDefensePower() < Card.Attack)))
                return true;
            if (Card.IsCode(CardId.Jackpot) && Card.IsDefense())
                return false;
            return DefaultMonsterRepos();
        }

        public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            // Lead with a smaller body when it can already clear a blocker.
            if (defenders != null && defenders.Count > 0)
            {
                ClientCard first = attackers.Where(c => defenders.Any(d => d.IsFaceup() && c.GetAttackPower() > d.GetDefensePower()))
                    .OrderBy(c => c.GetAttackPower()).FirstOrDefault();
                if (first != null)
                    return first;
            }
            return base.OnSelectAttacker(attackers, defenders);
        }

        private void ClearPromptState()
        {
            _lightsSummons.Clear();
            _cityReturnTop = false;
            _squeezeSearchMode = false;
            _reviveWithFallen = false;
            _dodgeTarget = null;
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _usedXyz.Clear();
            _stackedNames.Clear();
            _maxxC = _lightXyzOnly = _continuousSqueeze = _usedSqueeze = _usedLightsDraw = false;
            _sentAlbion = _carolSummon = false;
            _spentCielo = null;
            _puruliaCount = _nibiruPower = 0;
            _carolRefusedAt = -1;
            ClearPromptState();
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0)
                return;
            if (card.IsCode(CardId.Squeeze))
                _usedSqueeze = true;
            if (card.IsCode(CardId.BrightLights) && card.Location == CardLocation.Grave)
                _usedLightsDraw = true;
            if (card.IsCode(CardId.Cielo) && card.Location == CardLocation.MonsterZone)
                _spentCielo = card;
        }

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link == null || Duel.IsCurrentSolvingChainNegated())
                return;
            if (link.ActivatePlayer == 1)
            {
                if (link.IsActivateCode(CardId.Purulia))
                    ++_puruliaCount;
                if (link.IsActivateCode(CardId.MaxxC))
                    _maxxC = true;
                return;
            }
            if (link.IsActivateCode(CardId.Squeeze) && _squeezeSearchMode)
            {
                _continuousSqueeze = true;
                _rankSevenUntil = Duel.Turn + 1;
            }
            if (link.ActivateLocation == CardLocation.MonsterZone)
            {
                if ((link.IsActivateCode(CardId.Carol) && link.ActivateDescription == Util.GetStringId(CardId.Carol, 2)) ||
                    (link.IsActivateCode(CardId.Lapi) && link.ActivateDescription == Util.GetStringId(CardId.Lapi, 1)))
                    _lightXyzOnly = true;
                if (link.RelatedCard.HasType(CardType.Xyz))
                    _usedXyz.Add(link.RelatedCard);
            }
        }

        public override void OnDraw(int player)
        {
            base.OnDraw(player);
            if (player == 0)
                _knownTop = 0;
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (card == null)
                return;
            if (currentControler == 0 && currentLocation == (int)CardLocation.Grave && card.IsCode(CardId.Albion))
                _sentAlbion = true;
            if (previousControler == 0 && previousLocation == (int)CardLocation.MonsterZone)
            {
                _usedXyz.Remove(card);
                if (_spentCielo == card)
                    _spentCielo = null;
            }
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone && card.IsCode(CardId.Carol))
                _carolSummon = false;
            if (previousControler == 0 && previousLocation == (int)CardLocation.Deck &&
                currentLocation != previousLocation && card.IsCode(_knownTop))
                _knownTop = 0;
        }

        public override void OnChainEnd()
        {
            ClearPromptState();
            base.OnChainEnd();
        }

        // Optional hints about a publicly activated card. Cache only the
        // classification, never duel state. Missing scripts are inconclusive.
        private static class ScriptHints
        {
            [Flags]
            private enum Hint
            {
                None = 0,
                Search = 1,
                HandSummon = 2,
                Negation = 4,
                Protected = 8
            }

            private static readonly ConcurrentDictionary<int, Hint> Cache = new ConcurrentDictionary<int, Hint>();
            private static readonly string DirectoryPath = Environment.GetEnvironmentVariable("SHENGYUE_SCRIPT_DIR");

            private static Hint Read(int id)
            {
                if (id <= 0)
                    return Hint.None;
                try
                {
                    string directory = string.IsNullOrWhiteSpace(DirectoryPath)
                        ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "script") : DirectoryPath;
                    string path = Path.Combine(directory, "c" + id + ".lua");
                    if (!File.Exists(path) || new FileInfo(path).Length > 1024 * 1024)
                        return Hint.None;
                    string lua = File.ReadAllText(path);
                    Hint result = Hint.None;
                    if (lua.Contains("CATEGORY_SEARCH") || (lua.Contains("Duel.SendtoHand") && lua.Contains("LOCATION_DECK")))
                        result |= Hint.Search;
                    if (lua.Contains("Duel.SpecialSummon") && lua.Contains("LOCATION_HAND"))
                        result |= Hint.HandSummon;
                    if (lua.Contains("Duel.NegateActivation") || lua.Contains("Duel.NegateEffect"))
                        result |= Hint.Negation;
                    if (lua.Contains("EFFECT_INDESTRUCTABLE_EFFECT") || lua.Contains("EFFECT_INDESTRUCTABLE_COUNT"))
                        result |= Hint.Protected;
                    return result;
                }
                catch (IOException) { return Hint.None; }
                catch (UnauthorizedAccessException) { return Hint.None; }
                catch (ArgumentException) { return Hint.None; }
                catch (NotSupportedException) { return Hint.None; }
            }

            private static bool Has(int id, Hint hint)
            {
                return id > 0 && (Cache.GetOrAdd(id, Read) & hint) != 0;
            }

            public static bool Searches(int id) { return Has(id, Hint.Search); }
            public static bool SummonsFromHand(int id) { return Has(id, Hint.HandSummon); }
            public static bool Negates(int id) { return Has(id, Hint.Negation); }
            public static bool DestroyProtected(int id) { return Has(id, Hint.Protected); }
        }
    }
}
