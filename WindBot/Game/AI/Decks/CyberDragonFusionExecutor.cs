using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("CyberDragonFusion", "AI_CyberDragonFusion")]
    public class CyberDragonFusionExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Core = 23893227; // Cyber Dragon Core
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int Dragon = 70095154; // Cyber Dragon
            public const int Herz = 56364287; // Cyber Dragon Herz
            public const int Nachster = 1142880; // Cyber Dragon Nachster
            public const int Luminous = 66664203; // Cyber Dragon, the Luminous Mech Dragon (Overframe 66664204)
            public const int Chimera = 5370235; // Cyberdark Chimera
            public const int Wurm = 56100345; // Cyberdark Wurm
            public const int Regulus = 10604644; // Therion "King" Regulus
            public const int Jizukiru = 63941210; // Jizukiru, the Star Destroying Kaiju
            public const int Traveler = 81101309; // Night Train Blue Traveler
            public const int Convex = 43471513; // Convex Knight
            public const int Disablaster = 58707981; // Disablaster the Negation Fortress

            // Spell Cards
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Realm = 64753988; // Cyberdark Realm
            public const int Night = 84797028; // Clockwork Night
            public const int Bond = 37630732; // Power Bond
            public const int Emergency = 60600126; // Cyber Emergency
            public const int Rev = 33041277; // Cyber Revsystem
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Cyberload = 55704856; // Cyberload Fusion
            public const int Future = 92058902; // Future Fusion Nova (Overframe 92058903)
            public const int Switchyard = 76136345; // Revolving Switchyard
            public const int Repair = 86686671; // Cyber Repair Plant

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Knight = 41739381; // Clockwork Knight
            public const int Little = 29301450; // S:P Little Knight
            public const int Rampage = 84058253; // Chimeratech Rampage Dragon
            public const int Nova = 58069384; // Cyber Dragon Nova
            public const int Infinity = 10443957; // Cyber Dragon Infinity
            public const int Dawn = 8963089; // Heosvarog the Mechanical Dawn
            public const int Eternity = 82315403; // Cyber Eternity Dragon
            public const int Knuckle = 146746; // Double Headed Anger Knuckle
            public const int Gustav = 56910167; // Superdreadnought Rail Cannon Gustav Max
            public const int Rocket = 92359409; // Superdreadnought Rail Cannon Gustav Rocket
            public const int Genius = 22423493; // Qliphort Genius
            public const int Camellia = 63013339; // Sky Striker Ace - Camellia
            public const int Amatsu = 25072579; // Prototype Sky Striker Ace - Amatsu
            public const int Spectra = 23530726; // Surgical Striker - S.P.E.C.T.R.A.
        }

        private readonly HashSet<int> futureMaterials = new HashSet<int>();
        private bool bondDamagePending;

        public CyberDragonFusionExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Infinity, InfinityEffect);
            AddExecutor(ExecutorType.Activate, CardId.Dawn, () => Ready() && (AI.SelectingEffectYn || Respond()
                || ActivateDescription == Util.GetStringId(CardId.Dawn, 0)));
            AddExecutor(ExecutorType.Activate, CardId.Little, LittleEffect);
            AddExecutor(ExecutorType.Activate, CardId.Future, () => !Field(CardId.Future) && Bot.HasInDeck(CardId.Dragon)
                && Bot.HasInDeck(CardId.Core) && Bot.HasInDeck(CardId.Herz) && Bot.HasInExtra(CardId.Eternity));
            AddExecutor(ExecutorType.Activate, CardId.Eternity, () => Card.Location != CardLocation.Grave || Field(CardId.Dawn));
            AddExecutor(ExecutorType.Activate, CardId.Emergency, () => Card.Location != CardLocation.Grave
                && !Hand(CardId.Core) && !Field(CardId.Core) && Searchable(CardId.Core));
            AddExecutor(ExecutorType.SpSummon, CardId.Dragon);
            AddExecutor(ExecutorType.SpSummon, CardId.Luminous);
            AddExecutor(ExecutorType.Summon, CardId.Core);
            AddExecutor(ExecutorType.Activate, CardId.Core, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Realm, () => Card.Location != CardLocation.Hand || !Field(CardId.Realm));
            AddExecutor(ExecutorType.Summon, CardId.Chimera);
            AddExecutor(ExecutorType.SpSummon, CardId.Knight, () => Field(CardId.Realm) && Field(CardId.Chimera)
                && Searchable(CardId.Night) && (UseMaterials(CardId.Core) || UseMaterials(CardId.Chimera)));
            AddExecutor(ExecutorType.Activate, CardId.Knight, KnightEffect);
            AddExecutor(ExecutorType.Activate, CardId.Chimera, ChimeraEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Genius, () => RailPlan() && Hand(CardId.Bond) && UseMaterials(CardId.Knight, CardId.Chimera));
            AddExecutor(ExecutorType.SpSummon, CardId.Knuckle, () => Field(CardId.Eternity) && Hand(CardId.Bond) && UseMaterials(CardId.Knight, CardId.Chimera));
            AddExecutor(ExecutorType.SpSummon, CardId.Little, () => Hand(CardId.Bond) && UseMaterials(CardId.Knight, CardId.Chimera));
            AddExecutor(ExecutorType.Activate, CardId.Wurm, WurmEffect);
            AddExecutor(ExecutorType.Activate, CardId.Herz, () => Card.Location == CardLocation.Grave || Field(CardId.Wurm));
            AddExecutor(ExecutorType.Activate, CardId.Night, NightEffect);
            AddExecutor(ExecutorType.Activate, CardId.Traveler, TravelerEffect);
            AddExecutor(ExecutorType.Activate, CardId.Switchyard, () => Field(CardId.Genius)
                && (!Field(CardId.Switchyard) || AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Switchyard, 0)));
            AddExecutor(ExecutorType.Activate, CardId.Genius, () => Ready()
                && (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Genius, 1)));
            // If drawn, Convex can copy Traveler instead of waiting for Switchyard.
            AddExecutor(ExecutorType.Activate, CardId.Convex, () => Card.Location == CardLocation.Hand
                && Field(CardId.Traveler) && Bot.HasInExtra(CardId.Gustav));
            AddExecutor(ExecutorType.SpSummon, CardId.Gustav, () => UseMaterials(CardId.Traveler, CardId.Convex) || UseMaterials(CardId.Eternity, CardId.Jizukiru));
            AddExecutor(ExecutorType.Activate, CardId.Gustav, GustavEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Rocket, RankUp);
            AddExecutor(ExecutorType.Activate, CardId.Rocket, () => Respond() || Duel.Phase == DuelPhase.End);
            AddExecutor(ExecutorType.Activate, CardId.Regulus, RegulusEffect);
            AddExecutor(ExecutorType.Activate, CardId.Bond, PowerBondEffect);
            AddExecutor(ExecutorType.Activate, CardId.Rampage, RampageEffect);
            AddExecutor(ExecutorType.Activate, CardId.Cyberload, () => Field(CardId.Core) && Field(CardId.Rampage)
                && Bot.GetFaceupMonsters().Count(c => c.Id == CardId.Rampage) == 1 && Util.IsTurn1OrMain2());
            AddExecutor(ExecutorType.Activate, CardId.Rev, () => !Field(CardId.Nova) && !Field(CardId.Rampage));
            AddExecutor(ExecutorType.Activate, CardId.Repair, () => Field(CardId.Rampage) && Searchable(CardId.Disablaster));
            AddExecutor(ExecutorType.SpSummon, CardId.Disablaster, () => Field(CardId.Rampage) && !Field(CardId.Genius));
            AddExecutor(ExecutorType.SpSummon, CardId.Nova, () => !Field(CardId.Nova) && (!Field(CardId.Rampage) || Util.IsTurn1OrMain2())
                && Pair(5, CardId.Wurm, CardId.Rampage, CardId.Disablaster, CardId.Dragon, CardId.Herz, CardId.Luminous));
            // With a third Spell for Spectra after its negate, keep Camellia
            // available for a later Link and equip Herz instead.
            AddExecutor(ExecutorType.SpSummon, CardId.Spectra, () => Field(CardId.Nova)
                && (Bot.Graveyard.Count(c => c.HasType(CardType.Spell)) >= 3 || !Bot.HasInExtra(CardId.Camellia))
                && UseMaterials(CardId.Eternity, CardId.Knight, CardId.Genius));
            AddExecutor(ExecutorType.SpSummon, CardId.Camellia, CamelliaSummon);
            AddExecutor(ExecutorType.SpSummon, CardId.Spectra, () => UseMaterials(CardId.Camellia, CardId.Genius));
            AddExecutor(ExecutorType.Activate, CardId.Spectra, () => Ready() && Respond());
            AddExecutor(ExecutorType.SpSummon, CardId.Amatsu, () => UseMaterials(CardId.Camellia));
            AddExecutor(ExecutorType.Activate, CardId.Amatsu, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, CardId.Nova, NovaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Nachster, NachsterEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Infinity, () => Field(CardId.Nova) && UseMaterials(CardId.Nova));
            AddExecutor(ExecutorType.Activate, CardId.Luminous, LuminousEffect);
            AddExecutor(ExecutorType.Activate, CardId.Knuckle, ReviveKaiju);
            AddExecutor(ExecutorType.Summon, CardId.Nachster);
            AddExecutor(ExecutorType.Summon, CardId.Herz);
            // These two spent bodies only enable Little Knight's reactive banish.
            // Let the server enforce Nachster's Machine restriction if it resolved.
            AddExecutor(ExecutorType.SpSummon, CardId.Little, () => Util.IsTurn1OrMain2()
                && Bot.GetMonsterCount() == 2 && UseMaterials(CardId.Wurm, CardId.Nachster));
            FinishRoutes();
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            bondDamagePending = false;
        }

        public override void OnMove(ClientCard card, int previousControler, int previousLocation,
            int currentControler, int currentLocation)
        {
            base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
            if (previousControler != 0 || currentControler != 0 || previousLocation != (int)CardLocation.Extra
                || currentLocation != (int)CardLocation.MonsterZone || card == null || card.Data == null || card.Data.Attack <= 0)
                return;
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.IsActivateCode(CardId.Bond)
                && !Duel.IsCurrentSolvingChainNegated())
                bondDamagePending = true;
        }

        private bool PowerBondEffect()
        {
            // The End Phase damage survives using Rampage as Xyz material.
            // Avoid stacking it, and budget for Eternity if it is the only offer.
            if (bondDamagePending || Field(CardId.Knight) && Field(CardId.Chimera)) return false;
            int risk = Bot.ExtraDeck.Where(c => c.Data != null && c.HasType(CardType.Fusion))
                .Select(c => c.Data.Attack).DefaultIfEmpty(0).Max();
            return Bot.LifePoints > risk;
        }

        private bool UseMaterials(params int[] materials)
        {
            var bodies = Bot.GetFaceupMonsters().Where(c => materials.Contains(c.Id)).ToList();
            if (materials.Any(id => !bodies.Any(c => c.Id == id))) return false;
            AI.SelectMaterials(materials.Select(id => bodies.First(c => c.Id == id)).ToList());
            return true;
        }

        private bool KnightEffect()
        {
            if (Ready() && ActivateDescription == Util.GetStringId(CardId.Knight, 1) && Field(CardId.Wurm) && Grave(CardId.Chimera)
                && !Field(CardId.Chimera) && !Hand(CardId.Bond) && !Field(CardId.Genius) && !Field(CardId.Rampage))
            {
                AI.SelectCard(CardId.Chimera);
                AI.SelectNextCard(CardId.Wurm);
                return true;
            }
            if (!Ready() || !Field(CardId.Realm) || !AI.SelectingEffectYn && ActivateDescription != Util.GetStringId(CardId.Knight, 0))
                return false;
            AI.SelectCard(CardId.Realm);
            return true;
        }

        private bool ChimeraEffect()
        {
            if (Card.Location == CardLocation.Grave) return Bot.HasInDeck(CardId.Wurm);
            if (!Ready() || !Searchable(CardId.Bond)) return false;
            AI.SelectCard(CardId.Night, CardId.Realm, CardId.Rev, CardId.Emergency, _CardId.InfiniteImpermanence);
            return true;
        }

        private bool WurmEffect()
        {
            int send = Field(CardId.Knight) ? (RailPlan() ? CardId.Dragon : CardId.Luminous)
                : Field(CardId.Knuckle) ? CardId.Luminous : Field(CardId.Eternity) ? CardId.Nachster : CardId.Herz;
            AI.SelectCard(send, CardId.Dragon, CardId.Nachster);
            return true;
        }

        private bool NightEffect()
        {
            if (Card.Location != CardLocation.Grave) return !Field(CardId.Chimera) && !Field(CardId.Night) && EnemyBoard();
            int search = Field(CardId.Genius) ? CardId.Traveler : CardId.Regulus;
            if (!Searchable(search) || Hand(search)) return false;
            // Put a drawn Jizukiru in reach of Knuckle before Rampage resolves.
            if (Field(CardId.Knuckle) && Field(CardId.Eternity) && Hand(CardId.Jizukiru))
            {
                AI.SelectCard(CardId.Jizukiru);
                return true;
            }
            if (!Hand(CardId.Dragon) && !Hand(CardId.Realm)) return false;
            AI.SelectCard(CardId.Dragon, CardId.Realm);
            return true;
        }

        private bool RailPlan()
        {
            // Ranking up costs another card. Prefer the compact line when
            // there is no redundant card to pay for the extra interruption.
            return Live(CardId.Traveler) && Searchable(CardId.Switchyard) && Live(CardId.Convex)
                && (Hand(CardId.Traveler) || Hand(CardId.Rev) || Bot.Hand.GroupBy(c => c.Id).Any(group => group.Count() > 1));
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                if (cardId == CardId.Wurm || cardId == CardId.Eternity) return available & 0x0a;
                var genius = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Genius);
                if (genius != null && (cardId == CardId.Knight || cardId == CardId.Traveler))
                    return available & genius.GetLinkedZones();
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        private bool TravelerEffect()
        {
            if (!Field(CardId.Genius)) return false;
            if (Card.Location == CardLocation.Hand) return Searchable(CardId.Switchyard);
            if (!Field(CardId.Switchyard) || !Grave(CardId.Knight)) return false;
            AI.SelectCard(CardId.Knight);
            return true;
        }

        private bool RankUp()
        {
            if (!Field(CardId.Gustav)) return false;
            var cost = Bot.Hand.Where(c => c.Id != CardId.Bond && c.Id != CardId.Regulus && c.Id != CardId.Repair)
                .OrderByDescending(c => Bot.Hand.Count(other => other.Id == c.Id))
                .ThenByDescending(c => c.Id == CardId.Realm || c.Id == CardId.Rev).FirstOrDefault();
            if (cost == null || !UseMaterials(CardId.Gustav)) return false;
            AI.SelectCard(cost);
            return true;
        }

        private bool CamelliaSummon()
        {
            if (!Field(CardId.Genius) || !Field(CardId.Knight)) return false;
            if (Field(CardId.Nova) && Field(CardId.Eternity)) return UseMaterials(CardId.Eternity, CardId.Knight);
            if (Field(CardId.Core) && Hand(CardId.Disablaster)) return UseMaterials(CardId.Core, CardId.Knight);
            return Field(CardId.Dawn) && UseMaterials(CardId.Genius, CardId.Knight);
        }

        private bool RegulusEffect()
        {
            if (Card.Location != CardLocation.Hand) return Ready() && Respond();
            if (Field(CardId.Genius) || Field(CardId.Camellia) && Field(CardId.Dawn)) return false;
            if (Field(CardId.Spectra) && (Hand(CardId.Disablaster) || Field(CardId.Disablaster))) return false;
            AI.SelectCard(CardId.Camellia, CardId.Herz, CardId.Knight, CardId.Chimera, CardId.Core);
            return true;
        }

        private bool RampageEffect()
        {
            if (!Ready()) return false;
            if (!AI.SelectingEffectYn) return true;
            ClientCard spell = Util.GetBestEnemySpell();
            if (spell == null) return false;
            AI.SelectCard(spell);
            return true;
        }

        private bool NovaEffect()
        {
            if (Card.Location == CardLocation.Grave) return true;
            if (!Ready() || ActivateDescription != Util.GetStringId(CardId.Nova, 0)) return false;
            AI.SelectCard(CardId.Rampage, CardId.Dragon, CardId.Wurm);
            AI.SelectNextCard(CardId.Nachster, CardId.Dragon, CardId.Herz, CardId.Core);
            return true;
        }

        private bool NachsterEffect()
        {
            if (Card.Location == CardLocation.Hand)
            {
                if (!Hand(CardId.Herz) && !Hand(CardId.Dragon) && !Hand(CardId.Luminous)) return false;
                AI.SelectCard(CardId.Herz, CardId.Dragon, CardId.Luminous);
                return true;
            }
            if (!Ready()) return false;
            AI.SelectCard(CardId.Luminous, CardId.Rampage, CardId.Dragon, CardId.Nova);
            return true;
        }

        private bool LuminousEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Luminous, 0))
                return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled());
            return Field(CardId.Nachster) || Hand(CardId.Herz) || Hand(CardId.Dragon);
        }

        private bool ReviveKaiju()
        {
            if (Card.Location != CardLocation.MonsterZone || !Ready() || !Field(CardId.Dawn) || !Grave(CardId.Jizukiru)) return false;
            AI.SelectCard(CardId.Knuckle);
            AI.SelectNextCard(CardId.Jizukiru);
            return true;
        }

        private bool GustavEffect()
        {
            if (!Ready()) return false;
            AI.SelectCard(CardId.Convex, CardId.Eternity);
            return true;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Convex, 2)) return Field(CardId.Traveler);
            if (desc == Util.GetStringId(CardId.Rocket, 3)) return true;
            if (desc == Util.GetStringId(CardId.Spectra, 1)) return EnemyBoard();
            return base.OnSelectYesNo(desc);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (cardId == CardId.Herz && Field(CardId.Spectra) && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            return base.OnSelectPosition(cardId, positions);
        }

        private bool InfinityEffect()
        {
            if (!Ready()) return false;
            if (Duel.CurrentChain.Count != 0) return Respond();
            ClientCard target = Enemy.GetFaceupMonsters().Where(c => c.IsAttack() && !c.IsShouldNotBeTarget()
                && !c.IsShouldNotBeMonsterTarget()).OrderByDescending(c => c.Attack).FirstOrDefault();
            if (target == null && Field(CardId.Spectra))
                target = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == CardId.Herz && c.IsAttack());
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool LittleEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(CardId.Little, 0))
            {
                ClientCard target = Util.GetBestEnemyCard();
                if (target == null || !Util.IsTurn1OrMain2()) return false;
                AI.SelectCard(target);
                return true;
            }
            if (!Respond() || !Enemy.GetFaceupMonsters().Any()) return false;
            AI.SelectCard(CardId.Little);
            AI.SelectNextCard(Enemy.GetFaceupMonsters().OrderByDescending(c => c.Attack).First());
            return true;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.Emergency) return Prefer(cards, min, max, CardId.Core, CardId.Luminous, CardId.Dragon);
            if (source == CardId.Core) return Prefer(cards, min, max, Field(CardId.Rampage) ? (Field(CardId.Genius) ? CardId.Repair : CardId.Cyberload) : CardId.Realm, CardId.Emergency, CardId.Rev, CardId.Nachster, CardId.Luminous);
            if (source == CardId.Future)
            {
                if (hint == HintMsg.SpSummon)
                {
                    futureMaterials.Clear();
                    return Prefer(cards, min, max, CardId.Eternity);
                }
                // The core can request materials one by one. Keep the two
                // machines distinct so Herz can return Core after resolution.
                var materials = new[] { CardId.Core, CardId.Herz, CardId.Dragon }.Where(id => !futureMaterials.Contains(id))
                    .Select(id => cards.FirstOrDefault(c => c.Id == id && c.Controller == 0))
                    .Where(c => c != null).Take(max).ToList();
                if (materials.Count < min || materials.Count == 0) return null;
                foreach (ClientCard body in materials) futureMaterials.Add(body.Id);
                return materials;
            }
            if (source == CardId.Cyberload)
                return Prefer(cards, min, max, hint == HintMsg.SpSummon ? CardId.Rampage : CardId.Core, CardId.Luminous, CardId.Wurm);
            if (source == CardId.Night) return Prefer(cards, min, max, Field(CardId.Genius) ? CardId.Traveler : CardId.Regulus);
            if (source == CardId.Traveler) return Prefer(cards, min, max, CardId.Switchyard, CardId.Knight);
            if (source == CardId.Convex) return Prefer(cards, min, max, CardId.Traveler);
            if (source == CardId.Switchyard) return Prefer(cards, min, max, CardId.Convex);
            if (source == CardId.Genius) return Prefer(cards, min, max, CardId.Regulus);
            if (source == CardId.Repair) return Prefer(cards, min, max, CardId.Disablaster);
            if (source == CardId.Spectra && hint == HintMsg.Remove)
                return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(), min, max, CardId.Bond, CardId.Realm, CardId.Repair);
            if (source == CardId.Realm) return Prefer(cards, min, max, CardId.Chimera, CardId.Wurm);
            if (source == CardId.Chimera && hint == HintMsg.ToGrave) return Prefer(cards, min, max, CardId.Wurm);
            if (source == CardId.Herz) return Prefer(cards, min, max, Grave(CardId.Core) && !Field(CardId.Wurm) ? CardId.Core : CardId.Dragon, CardId.Dragon, CardId.Core);
            if (source == CardId.Wurm) return Prefer(cards, min, max, CardId.Realm, CardId.Emergency, CardId.Rev);
            if (source == CardId.Rampage && hint == HintMsg.ToGrave)
            {
                if (Field(CardId.Knuckle) && Grave(CardId.Jizukiru) && Grave(CardId.Luminous))
                    return Prefer(cards, min, max, CardId.Nachster);
                // A Realm opener uses Herz to find Core and Cyberload. The second
                // Rampage sets up Nova and Nachster, reserving a Level 10 for Knuckle.
                bool realmStart = !Field(CardId.Wurm) && !Field(CardId.Eternity) && !Grave(CardId.Core) && !Grave(CardId.Herz)
                    && Bot.GetFaceupMonsters().Count(c => c.Id == CardId.Rampage) == 1;
                ClientCard first = cards.FirstOrDefault(c => c.Id == (realmStart ? CardId.Herz : Field(CardId.Knuckle) ? CardId.Jizukiru : CardId.Luminous));
                ClientCard second = cards.FirstOrDefault(c => c.Id == (realmStart || Field(CardId.Genius) && Grave(CardId.Nachster) ? CardId.Core : CardId.Nachster));
                if (min <= 2 && max >= 2 && first != null && second != null)
                    return new List<ClientCard> { first, second };
                int count = cards.Count >= 2 && max >= 2 ? 2 : min;
                return Prefer(cards, count, max, CardId.Nachster, CardId.Luminous, CardId.Herz, CardId.Dragon);
            }
            if (source == CardId.Bond || source == CardId.Luminous || source == CardId.Nova)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, source == CardId.Bond ? CardId.Rampage : source == CardId.Nova ? CardId.Eternity : CardId.Dawn, CardId.Rampage);
                if (hint == HintMsg.FusionMaterial)
                {
                    if (source == CardId.Bond && Field(CardId.Wurm))
                    {
                        // Only the two Dragons in the GY. Save Wurm for Nova
                        // and the other Machines for the subsequent revivals.
                        var pair = Prefer(cards, min, max, CardId.Core, CardId.Dragon);
                        if (pair == null && (cancelable || min == 0)) return new List<ClientCard>();
                        return pair;
                    }
                    return Prefer(cards, min, max, source == CardId.Bond ? CardId.Core : CardId.Nachster, CardId.Dragon, CardId.Herz, CardId.Core, CardId.Luminous, CardId.Wurm);
                }
            }
            if (hint == HintMsg.Disable || hint == HintMsg.Destroy) return Threat(cards, min, max);
            return null;
        }
    }
}
