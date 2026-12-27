using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("CyberDragonFusion", "AI_CyberDragonFusion")]
    public class CyberDragonFusionExecutor : RouteExecutor
    {
        private const int Core = 23893227;
        private const int Dragon = 70095154;
        private const int Herz = 56364287;
        private const int Nachster = 1142880;
        private const int Luminous = 66664203;
        private const int Chimera = 5370235;
        private const int Wurm = 56100345;
        private const int Realm = 64753988;
        private const int Night = 84797028;
        private const int Regulus = 10604644;
        private const int Bond = 37630732;
        private const int Emergency = 60600126;
        private const int Rev = 33041277;
        private const int Knight = 41739381;
        private const int Little = 29301450;
        private const int Rampage = 84058253;
        private const int Nova = 58069384;
        private const int Infinity = 10443957;
        private const int Dawn = 8963089;
        private const int Cyberload = 55704856;
        private const int Future = 92058902;
        private const int Eternity = 82315403;
        private const int Knuckle = 146746;
        private const int Jizukiru = 63941210;
        private const int Gustav = 56910167;
        private const int Rocket = 92359409;
        private const int Traveler = 81101309;
        private const int Switchyard = 76136345;
        private const int Convex = 43471513;
        private const int Genius = 22423493;
        private const int Repair = 86686671;
        private const int Disablaster = 58707981;
        private const int Camellia = 63013339;
        private const int Amatsu = 25072579;
        private const int Spectra = 23530726;

        private readonly HashSet<int> futureMaterials = new HashSet<int>();

        public CyberDragonFusionExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Infinity, InfinityEffect);
            AddExecutor(ExecutorType.Activate, Dawn, () => Ready() && (AI.SelectingEffectYn || Respond()
                || ActivateDescription == Util.GetStringId(Dawn, 0)));
            AddExecutor(ExecutorType.Activate, Little, LittleEffect);
            AddExecutor(ExecutorType.Activate, Future, () => !Field(Future) && Bot.HasInDeck(Dragon)
                && Bot.HasInDeck(Core) && Bot.HasInDeck(Herz) && Bot.HasInExtra(Eternity));
            AddExecutor(ExecutorType.Activate, Eternity, () => Card.Location != CardLocation.Grave || Field(Dawn));
            AddExecutor(ExecutorType.Activate, Emergency, () => Card.Location != CardLocation.Grave
                && !Hand(Core) && !Field(Core) && Searchable(Core));
            AddExecutor(ExecutorType.SpSummon, Dragon);
            AddExecutor(ExecutorType.SpSummon, Luminous);
            AddExecutor(ExecutorType.Summon, Core);
            AddExecutor(ExecutorType.Activate, Core, Ready);
            AddExecutor(ExecutorType.Activate, Realm, () => Card.Location != CardLocation.Hand || !Field(Realm));
            AddExecutor(ExecutorType.Summon, Chimera);
            AddExecutor(ExecutorType.SpSummon, Knight, () => Field(Realm) && Field(Chimera)
                && Searchable(Night) && (UseMaterials(Core) || UseMaterials(Chimera)));
            AddExecutor(ExecutorType.Activate, Knight, KnightEffect);
            AddExecutor(ExecutorType.Activate, Chimera, ChimeraEffect);
            AddExecutor(ExecutorType.SpSummon, Genius, () => RailPlan() && Hand(Bond) && UseMaterials(Knight, Chimera));
            AddExecutor(ExecutorType.SpSummon, Knuckle, () => Field(Eternity) && Hand(Bond) && UseMaterials(Knight, Chimera));
            AddExecutor(ExecutorType.SpSummon, Little, () => Hand(Bond) && UseMaterials(Knight, Chimera));
            AddExecutor(ExecutorType.Activate, Wurm, WurmEffect);
            AddExecutor(ExecutorType.Activate, Herz, () => Card.Location == CardLocation.Grave || Field(Wurm));
            AddExecutor(ExecutorType.Activate, Night, NightEffect);
            AddExecutor(ExecutorType.Activate, Traveler, TravelerEffect);
            AddExecutor(ExecutorType.Activate, Switchyard, () => Field(Genius)
                && (!Field(Switchyard) || AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(Switchyard, 0)));
            AddExecutor(ExecutorType.Activate, Genius, () => Ready()
                && (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(Genius, 1)));
            AddExecutor(ExecutorType.SpSummon, Gustav, () => UseMaterials(Traveler, Convex) || UseMaterials(Eternity, Jizukiru));
            AddExecutor(ExecutorType.Activate, Gustav, GustavEffect);
            AddExecutor(ExecutorType.SpSummon, Rocket, RankUp);
            AddExecutor(ExecutorType.Activate, Rocket, () => Respond() || Duel.Phase == DuelPhase.End);
            AddExecutor(ExecutorType.Activate, Regulus, RegulusEffect);
            AddExecutor(ExecutorType.Activate, Bond, () => Bot.LifePoints > 2100 && !(Field(Knight) && Field(Chimera)));
            AddExecutor(ExecutorType.Activate, Rampage, RampageEffect);
            AddExecutor(ExecutorType.Activate, Cyberload, () => Field(Core) && Field(Rampage)
                && Bot.GetFaceupMonsters().Count(c => c.Id == Rampage) == 1 && Util.IsTurn1OrMain2());
            AddExecutor(ExecutorType.Activate, Rev, () => !Field(Nova) && !Field(Rampage));
            AddExecutor(ExecutorType.Activate, Repair, () => Field(Rampage) && Searchable(Disablaster));
            AddExecutor(ExecutorType.SpSummon, Disablaster, () => Field(Rampage) && !Field(Genius));
            AddExecutor(ExecutorType.SpSummon, Nova, () => !Field(Nova) && (!Field(Rampage) || Util.IsTurn1OrMain2())
                && Pair(5, Wurm, Rampage, Disablaster, Dragon, Herz, Luminous));
            // With a third Spell for Spectra after its negate, keep Camellia
            // available for a later Link and equip Herz instead.
            AddExecutor(ExecutorType.SpSummon, Spectra, () => Field(Nova)
                && (Bot.Graveyard.Count(c => c.HasType(CardType.Spell)) >= 3 || !Bot.HasInExtra(Camellia))
                && UseMaterials(Eternity, Knight, Genius));
            AddExecutor(ExecutorType.SpSummon, Camellia, CamelliaSummon);
            AddExecutor(ExecutorType.SpSummon, Spectra, () => UseMaterials(Camellia, Genius));
            AddExecutor(ExecutorType.Activate, Spectra, () => Ready() && Respond());
            AddExecutor(ExecutorType.SpSummon, Amatsu, () => UseMaterials(Camellia));
            AddExecutor(ExecutorType.Activate, Amatsu, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, Nova, NovaEffect);
            AddExecutor(ExecutorType.Activate, Nachster, NachsterEffect);
            AddExecutor(ExecutorType.SpSummon, Infinity, () => Field(Nova) && UseMaterials(Nova));
            AddExecutor(ExecutorType.Activate, Luminous, LuminousEffect);
            AddExecutor(ExecutorType.Activate, Knuckle, ReviveKaiju);
            AddExecutor(ExecutorType.Summon, Nachster);
            AddExecutor(ExecutorType.Summon, Herz);
            FinishRoutes();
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
            if (Ready() && ActivateDescription == Util.GetStringId(Knight, 1) && Field(Wurm) && Grave(Chimera)
                && !Field(Chimera) && !Hand(Bond) && !Field(Genius) && !Field(Rampage))
            {
                AI.SelectCard(Chimera);
                AI.SelectNextCard(Wurm);
                return true;
            }
            if (!Ready() || !Field(Realm) || !AI.SelectingEffectYn && ActivateDescription != Util.GetStringId(Knight, 0))
                return false;
            AI.SelectCard(Realm);
            return true;
        }

        private bool ChimeraEffect()
        {
            if (Card.Location == CardLocation.Grave) return Bot.HasInDeck(Wurm);
            if (!Ready() || !Searchable(Bond)) return false;
            AI.SelectCard(Night, Realm, Rev, Emergency, _CardId.InfiniteImpermanence);
            return true;
        }

        private bool WurmEffect()
        {
            int send = Field(Knight) ? (RailPlan() ? Dragon : Luminous)
                : Field(Knuckle) ? Luminous : Field(Eternity) ? Nachster : Herz;
            AI.SelectCard(send, Dragon, Nachster);
            return true;
        }

        private bool NightEffect()
        {
            if (Card.Location != CardLocation.Grave) return !Field(Chimera) && !Field(Night) && EnemyBoard();
            int search = Field(Genius) ? Traveler : Regulus;
            if (!Searchable(search) || Hand(search) || !Hand(Dragon) && !Hand(Realm)) return false;
            AI.SelectCard(Dragon, Realm);
            return true;
        }

        private bool RailPlan()
        {
            // Ranking up costs another card. Prefer the compact line when
            // there is no redundant card to pay for the extra interruption.
            return Live(Traveler) && Searchable(Switchyard) && Bot.HasInDeck(Convex)
                && (Hand(Traveler) || Hand(Rev) || Bot.Hand.GroupBy(c => c.Id).Any(group => group.Count() > 1));
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                if (cardId == Wurm || cardId == Eternity) return available & 0x0a;
                var genius = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == Genius);
                if (genius != null && (cardId == Knight || cardId == Traveler))
                    return available & genius.GetLinkedZones();
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        private bool TravelerEffect()
        {
            if (!Field(Genius)) return false;
            if (Card.Location == CardLocation.Hand) return Searchable(Switchyard);
            if (!Field(Switchyard) || !Grave(Knight)) return false;
            AI.SelectCard(Knight);
            return true;
        }

        private bool RankUp()
        {
            if (!Field(Gustav)) return false;
            var cost = Bot.Hand.Where(c => c.Id != Bond && c.Id != Regulus && c.Id != Repair)
                .OrderByDescending(c => Bot.Hand.Count(other => other.Id == c.Id))
                .ThenByDescending(c => c.Id == Realm || c.Id == Rev).FirstOrDefault();
            if (cost == null || !UseMaterials(Gustav)) return false;
            AI.SelectCard(cost);
            return true;
        }

        private bool CamelliaSummon()
        {
            if (!Field(Genius) || !Field(Knight)) return false;
            if (Field(Nova) && Field(Eternity)) return UseMaterials(Eternity, Knight);
            if (Field(Core) && Hand(Disablaster)) return UseMaterials(Core, Knight);
            return Field(Dawn) && UseMaterials(Genius, Knight);
        }

        private bool RegulusEffect()
        {
            if (Card.Location != CardLocation.Hand) return Ready() && Respond();
            if (Field(Genius) || Field(Camellia) && Field(Dawn)) return false;
            if (Field(Spectra) && (Hand(Disablaster) || Field(Disablaster))) return false;
            AI.SelectCard(Camellia, Herz, Knight, Chimera, Core);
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
            if (!Ready() || ActivateDescription != Util.GetStringId(Nova, 0)) return false;
            AI.SelectCard(Rampage, Dragon, Wurm);
            AI.SelectNextCard(Nachster, Dragon, Herz, Core);
            return true;
        }

        private bool NachsterEffect()
        {
            if (Card.Location == CardLocation.Hand)
            {
                if (!Hand(Herz) && !Hand(Dragon) && !Hand(Luminous)) return false;
                AI.SelectCard(Herz, Dragon, Luminous);
                return true;
            }
            if (!Ready()) return false;
            AI.SelectCard(Luminous, Rampage, Dragon, Nova);
            return true;
        }

        private bool LuminousEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(Luminous, 0))
                return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled());
            return Field(Nachster) || Hand(Herz) || Hand(Dragon);
        }

        private bool ReviveKaiju()
        {
            if (Card.Location != CardLocation.MonsterZone || !Ready() || !Field(Dawn) || !Grave(Jizukiru)) return false;
            AI.SelectCard(Knuckle);
            AI.SelectNextCard(Jizukiru);
            return true;
        }

        private bool GustavEffect()
        {
            if (!Ready()) return false;
            AI.SelectCard(Convex, Eternity);
            return true;
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Rocket, 3)) return true;
            if (desc == Util.GetStringId(Spectra, 1)) return EnemyBoard();
            return base.OnSelectYesNo(desc);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (cardId == Herz && Field(Spectra) && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            return base.OnSelectPosition(cardId, positions);
        }

        private bool InfinityEffect()
        {
            if (!Ready()) return false;
            if (Duel.CurrentChain.Count != 0) return Respond();
            ClientCard target = Enemy.GetFaceupMonsters().Where(c => c.IsAttack() && !c.IsShouldNotBeTarget()
                && !c.IsShouldNotBeMonsterTarget()).OrderByDescending(c => c.Attack).FirstOrDefault();
            if (target == null && Field(Spectra))
                target = Bot.GetFaceupMonsters().FirstOrDefault(c => c.Id == Herz && c.IsAttack());
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        private bool LittleEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription == Util.GetStringId(Little, 0))
            {
                ClientCard target = Util.GetBestEnemyCard();
                if (target == null || !Util.IsTurn1OrMain2()) return false;
                AI.SelectCard(target);
                return true;
            }
            if (!Respond() || !Enemy.GetFaceupMonsters().Any()) return false;
            AI.SelectCard(Little);
            AI.SelectNextCard(Enemy.GetFaceupMonsters().OrderByDescending(c => c.Attack).First());
            return true;
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == Emergency) return Prefer(cards, min, max, Core, Luminous, Dragon);
            if (source == Core) return Prefer(cards, min, max, Field(Rampage) ? (Field(Genius) ? Repair : Cyberload) : Realm, Emergency, Rev, Nachster, Luminous);
            if (source == Future)
            {
                if (hint == HintMsg.SpSummon)
                {
                    futureMaterials.Clear();
                    return Prefer(cards, min, max, Eternity);
                }
                // The core can request materials one by one. Keep the two
                // machines distinct so Herz can return Core after resolution.
                var materials = new[] { Core, Herz, Dragon }.Where(id => !futureMaterials.Contains(id))
                    .Select(id => cards.FirstOrDefault(c => c.Id == id && c.Controller == 0))
                    .Where(c => c != null).Take(max).ToList();
                if (materials.Count < min || materials.Count == 0) return null;
                foreach (ClientCard body in materials) futureMaterials.Add(body.Id);
                return materials;
            }
            if (source == Cyberload)
                return Prefer(cards, min, max, hint == HintMsg.SpSummon ? Rampage : Core, Luminous, Wurm);
            if (source == Night) return Prefer(cards, min, max, Field(Genius) ? Traveler : Regulus);
            if (source == Traveler) return Prefer(cards, min, max, Switchyard, Knight);
            if (source == Switchyard) return Prefer(cards, min, max, Convex);
            if (source == Genius) return Prefer(cards, min, max, Regulus);
            if (source == Repair) return Prefer(cards, min, max, Disablaster);
            if (source == Spectra && hint == HintMsg.Remove)
                return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(), min, max, Bond, Realm, Repair);
            if (source == Realm) return Prefer(cards, min, max, Chimera, Wurm);
            if (source == Chimera && hint == HintMsg.ToGrave) return Prefer(cards, min, max, Wurm);
            if (source == Herz) return Prefer(cards, min, max, Grave(Core) && !Field(Wurm) ? Core : Dragon, Dragon, Core);
            if (source == Wurm) return Prefer(cards, min, max, Realm, Emergency, Rev);
            if (source == Rampage && hint == HintMsg.ToGrave)
            {
                // A Realm opener uses Herz to find Core and Cyberload. The second
                // Rampage sets up Nova and Nachster, reserving a Level 10 for Knuckle.
                bool realmStart = !Field(Wurm) && !Field(Eternity) && !Grave(Core) && !Grave(Herz)
                    && Bot.GetFaceupMonsters().Count(c => c.Id == Rampage) == 1;
                ClientCard first = cards.FirstOrDefault(c => c.Id == (realmStart ? Herz : Field(Knuckle) ? Jizukiru : Luminous));
                ClientCard second = cards.FirstOrDefault(c => c.Id == (realmStart || Field(Genius) && Grave(Nachster) ? Core : Nachster));
                if (min <= 2 && max >= 2 && first != null && second != null)
                    return new List<ClientCard> { first, second };
                int count = cards.Count >= 2 && max >= 2 ? 2 : min;
                return Prefer(cards, count, max, Nachster, Luminous, Herz, Dragon);
            }
            if (source == Bond || source == Luminous || source == Nova)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, source == Bond ? Rampage : source == Nova ? Eternity : Dawn, Rampage);
                if (hint == HintMsg.FusionMaterial)
                {
                    if (source == Bond && Field(Wurm))
                    {
                        // Only the two Dragons in the GY. Save Wurm for Nova
                        // and the other Machines for the subsequent revivals.
                        var pair = Prefer(cards, min, max, Core, Dragon);
                        if (pair == null && (cancelable || min == 0)) return new List<ClientCard>();
                        return pair;
                    }
                    return Prefer(cards, min, max, source == Bond ? Core : Nachster, Dragon, Herz, Core, Luminous, Wurm);
                }
            }
            if (hint == HintMsg.Disable || hint == HintMsg.Destroy) return Threat(cards, min, max);
            return null;
        }
    }
}
