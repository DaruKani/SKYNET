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
        private const int End = 1546123;
        private const int Twin = 74157028;
        private const int Megafleet = 87116928;

        public CyberDragonFusionExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Infinity, InfinityEffect);
            AddExecutor(ExecutorType.Activate, Dawn, () => Ready() && (AI.SelectingEffectYn || Respond()
                || ActivateDescription == Util.GetStringId(Dawn, 0)));
            AddExecutor(ExecutorType.Activate, Little, LittleEffect);
            AddExecutor(ExecutorType.Activate, Emergency, () => Card.Location != CardLocation.Grave
                && !Hand(Core) && !Field(Core) && Searchable(Core));
            AddExecutor(ExecutorType.SpSummon, Dragon);
            AddExecutor(ExecutorType.SpSummon, Luminous);
            AddExecutor(ExecutorType.Summon, Core);
            AddExecutor(ExecutorType.Activate, Core, Ready);
            AddExecutor(ExecutorType.Activate, Realm, () => Card.Location != CardLocation.Hand || !Field(Realm));
            AddExecutor(ExecutorType.Summon, Chimera);
            AddExecutor(ExecutorType.SpSummon, Knight, () => Field(Realm) && Field(Chimera)
                && Searchable(Night) && UseMaterials(Core));
            AddExecutor(ExecutorType.Activate, Knight, KnightEffect);
            AddExecutor(ExecutorType.Activate, Chimera, ChimeraEffect);
            AddExecutor(ExecutorType.SpSummon, Little, () => Hand(Bond) && UseMaterials(Knight, Chimera));
            AddExecutor(ExecutorType.Activate, Wurm, WurmEffect);
            AddExecutor(ExecutorType.Activate, Herz, () => Card.Location == CardLocation.Grave || Field(Wurm));
            AddExecutor(ExecutorType.Activate, Night, NightEffect);
            AddExecutor(ExecutorType.Activate, Regulus, RegulusEffect);
            AddExecutor(ExecutorType.Activate, Bond, () => Bot.LifePoints > 2100 && !(Field(Knight) && Field(Chimera)));
            AddExecutor(ExecutorType.Activate, Rampage, RampageEffect);
            AddExecutor(ExecutorType.Activate, Rev, () => !Field(Nova) && !Field(Rampage));
            AddExecutor(ExecutorType.SpSummon, Nova, () => !Field(Nova) && (!Field(Rampage) || Util.IsTurn1OrMain2())
                && Pair(5, Wurm, Rampage, Dragon, Herz, Luminous));
            AddExecutor(ExecutorType.Activate, Nova, NovaEffect);
            AddExecutor(ExecutorType.Activate, Nachster, NachsterEffect);
            AddExecutor(ExecutorType.SpSummon, Infinity, () => Field(Nova) && UseMaterials(Nova));
            AddExecutor(ExecutorType.Activate, Luminous, LuminousEffect);
            AddExecutor(ExecutorType.SpSummon, Megafleet, () => Enemy.MonsterZone.Skip(5).Any(c => c != null));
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
            AI.SelectCard(Herz, Dragon, Nachster);
            return true;
        }

        private bool NightEffect()
        {
            if (Card.Location != CardLocation.Grave) return !Field(Chimera) && !Field(Night) && EnemyBoard();
            if (!Searchable(Regulus) || Hand(Regulus) || !Hand(Dragon)) return false;
            AI.SelectCard(Dragon);
            return true;
        }

        private bool RegulusEffect()
        {
            if (Card.Location != CardLocation.Hand) return Ready() && Respond();
            AI.SelectCard(Herz, Knight, Chimera, Core);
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

        private bool InfinityEffect()
        {
            if (!Ready()) return false;
            if (Duel.CurrentChain.Count != 0) return Respond();
            ClientCard target = Enemy.GetFaceupMonsters().Where(c => c.IsAttack() && !c.IsShouldNotBeTarget()
                && !c.IsShouldNotBeMonsterTarget()).OrderByDescending(c => c.Attack).FirstOrDefault();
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
            if (source == Core) return Prefer(cards, min, max, Realm, Emergency, Rev, Nachster, Luminous);
            if (source == Realm) return Prefer(cards, min, max, Chimera, Wurm);
            if (source == Chimera && hint == HintMsg.ToGrave) return Prefer(cards, min, max, Wurm);
            if (source == Herz) return Prefer(cards, min, max, Dragon, Core);
            if (source == Wurm) return Prefer(cards, min, max, Realm, Emergency, Rev);
            if (source == Rampage && hint == HintMsg.ToGrave)
            {
                // The two mills must provide both Nova's target and Nachster's target.
                ClientCard first = cards.FirstOrDefault(c => c.Id == Luminous);
                ClientCard second = cards.FirstOrDefault(c => c.Id == Nachster);
                if (min <= 2 && max >= 2 && first != null && second != null)
                    return new List<ClientCard> { first, second };
                int count = cards.Count >= 2 && max >= 2 ? 2 : min;
                return Prefer(cards, count, max, Nachster, Luminous, Herz, Dragon);
            }
            if (source == Bond || source == Luminous || source == Nova)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, source == Bond ? Rampage : source == Nova ? End : Dawn, Rampage, Twin);
                if (hint == HintMsg.FusionMaterial)
                    return Prefer(cards, min, max, source == Bond ? Core : Nachster, Dragon, Herz, Core, Luminous);
            }
            if (hint == HintMsg.Disable || hint == HintMsg.Destroy) return Threat(cards, min, max);
            return null;
        }
    }
}
