using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("DoomZ", "AI_DoomZ")]
    public class DoomZExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Elara = 54265980; // DoomZ VII Seven - Elara
            public const int Amalthe = 28877382; // DoomZ V Five - Amalthe
            public const int Drastea = 92472273; // DoomZ XII Zero - Drastea
            public const int Patron = 81650695; // Power Patron DoomZ
            public const int Jupredo = 43871165; // Jupredo the Shademachine Power Patron
            public const int Medius = 97556336; // Medius the Pure
            public const int Vidolium = 70488851; // Vidolium the Unstable Power Patron of Unity
            public const int Regulus = 10604644; // Therion "King" Regulus
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring

            // Spell Cards
            public const int Change = 38007649; // DoomZ Change
            public const int Raiders = 32442017; // DoomZ Raiders
            public const int Adrasteia = 84054556; // DoomZ Command "A.D.R.A.S.T.E.I.A."
            public const int Doomdurg = 68831625; // DoomZ Command "D.O.O.M.D.U.R.G."
            public const int Terminus = 25661743; // Prohibited Power Patron Portal - Terminus
            public const int Vidolia = 51669847; // Plundered Power Patron Plane - Vidolia
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int Destruction = 80320877; // DoomZ Destruction
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Diactorus = 31010081; // DoomZ Break - Diactorus
            public const int Graflareio = 65848113; // DoomZ XIII Over - Graflareio
            public const int Drastrius = 95626382; // DoomZ XII End - Drastrius
            public const int Merrymaker = 48285768; // Springans Merrymaker
            public const int Champion = 11132674; // Gigantic "Champion" Sargas
            public const int Jupiter = 68231287; // Jupiter the Power Patron of Destruction
            public const int Knight = 41739381; // Clockwork Knight
            public const int Varudras = 70636044; // Varudras, the Final Bringer of the End Times
        }

        // Track the actual use of once-per-turn effects even if a link was
        // negated. Success (equips, bodies and searches) is read from the field.
        private readonly HashSet<int> usedDescriptions = new HashSet<int>();

        public override void OnChainSolved(int chainIndex)
        {
            base.OnChainSolved(chainIndex);
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && link.ActivatePlayer == 0 && link.ActivateDescription > 0)
                usedDescriptions.Add(link.ActivateDescription);
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            usedDescriptions.Clear();
        }

        private bool Used(int id, int offset)
        {
            return usedDescriptions.Contains(Util.GetStringId(id, offset));
        }

        private bool Monster(int id)
        {
            return Bot.HasInMonstersZone(id, faceUp: true);
        }

        private bool Accessible(int id)
        {
            return Hand(id) || Bot.HasInSpellZone(id);
        }

        private bool ChangeInChain()
        {
            return Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 0 && c.IsActivateCode(CardId.Change)
                && !c.HasLocation(CardLocation.Grave));
        }

        private bool EnemyMonster()
        {
            return Enemy.GetFaceupMonsters().Count > 0;
        }

        public DoomZExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Drastrius, DrastriusEffect);
            AddExecutor(ExecutorType.Activate, CardId.Drastea, () => Ready() && ChangeInChain()
                && ActivateDescription == Util.GetStringId(CardId.Drastea, 1) && DrasteaEffect());
            AddExecutor(ExecutorType.Activate, CardId.Varudras, () => Ready() && (Respond()
                || (Card.Location == CardLocation.Grave || Bot.BattlingMonster == Card) && EnemyBoard()));
            AddExecutor(ExecutorType.Activate, CardId.Regulus, () => Ready() && Card.Location == CardLocation.MonsterZone && Respond());
            AddExecutor(ExecutorType.Activate, CardId.Destruction, UseDestruction);

            AddExecutor(ExecutorType.Summon, CardId.Elara, () => !Monster(CardId.Elara));
            AddExecutor(ExecutorType.Summon, CardId.Amalthe, () => !Monster(CardId.Amalthe) && !Monster(CardId.Elara));
            AddExecutor(ExecutorType.Activate, CardId.Elara, SmallDragon);
            AddExecutor(ExecutorType.Activate, CardId.Amalthe, SmallDragon);
            AddExecutor(ExecutorType.Activate, CardId.Diactorus, () => Ready() && (Card.Location == CardLocation.Grave
                || EnemyMonster() && (Hand(CardId.Patron) || Hand(CardId.Amalthe) || Hand(CardId.Jupredo))));
            AddExecutor(ExecutorType.SpSummon, CardId.Graflareio, OverlayGraflareio);
            AddExecutor(ExecutorType.Activate, CardId.Graflareio, () => Ready() && (Card.Location == CardLocation.Grave
                || DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, CardId.Adrasteia, UseAdrasteia);
            AddExecutor(ExecutorType.Activate, CardId.Patron, PatronEffect);
            AddExecutor(ExecutorType.Activate, CardId.Medius, () => Ready() && Card.Location == CardLocation.MonsterZone);
            AddExecutor(ExecutorType.SpSummon, CardId.Knight, () => ClockworkLine() && !Used(CardId.Raiders, 0) && Overlay(CardId.Jupredo));
            AddExecutor(ExecutorType.Activate, CardId.Jupredo, JupredoEffect);
            AddExecutor(ExecutorType.Activate, CardId.Vidolium, VidoliumEffect);
            AddExecutor(ExecutorType.Activate, CardId.Raiders, UseRaiders);
            AddExecutor(ExecutorType.Activate, CardId.Doomdurg, () => Ready() && CommandPair() && Card.IsFacedown());
            AddExecutor(ExecutorType.Activate, CardId.Change, () => CommandPair() && Field(CardId.Doomdurg) && UseChange());
            AddExecutor(ExecutorType.SpSummon, CardId.Merrymaker, () => !Monster(CardId.Champion) && Pair(4, CardId.Elara, CardId.Amalthe, CardId.Medius));
            AddExecutor(ExecutorType.Activate, CardId.Merrymaker, () => Ready() && Duel.Player == 1
                && ActivateDescription == Util.GetStringId(CardId.Merrymaker, 1) && (Util.IsChainTarget(Card) || EnemyMonster()));
            AddExecutor(ExecutorType.SpSummon, CardId.Champion, () => Overlay(CardId.Merrymaker));
            AddExecutor(ExecutorType.Activate, CardId.Champion, ChampionEffect);
            AddExecutor(ExecutorType.Activate, CardId.Regulus, () => Ready() && Card.Location == CardLocation.Hand
                && !Monster(CardId.Regulus) && !Monster(CardId.Patron) && !Monster(CardId.Graflareio));
            AddExecutor(ExecutorType.Activate, CardId.Drastea, DrasteaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Doomdurg, () => Ready() && (Card.Location == CardLocation.Hand || Card.IsFacedown())
                && (Monster(CardId.Drastea) || Monster(CardId.Drastrius)));
            AddExecutor(ExecutorType.Activate, CardId.Change, UseChange);

            AddExecutor(ExecutorType.Activate, CardId.Terminus, UseTerminus);
            AddExecutor(ExecutorType.Summon, CardId.Medius, () => !Monster(CardId.Medius));
            AddExecutor(ExecutorType.Activate, CardId.Vidolia, UseVidolia);
            AddExecutor(ExecutorType.SpSummon, CardId.Varudras, () => Pair(10, CardId.Jupredo));
            AddExecutor(ExecutorType.Activate, CardId.Jupiter, () => Ready() && (ActivateDescription == Util.GetStringId(CardId.Jupiter, 1)
                || Card.Overlays.Contains(CardId.Drastea) || Grave(CardId.Drastea) || Grave(CardId.Elara)
                || Grave(CardId.Amalthe) || EnemyBoard()));
            AddExecutor(ExecutorType.SpSummon, CardId.Jupiter, JupiterOverlay);
            AddExecutor(ExecutorType.Activate, CardId.Medius, () => Ready() && Card.Location == CardLocation.Grave
                && !Monster(CardId.Champion) && (Monster(CardId.Elara) || Monster(CardId.Amalthe) || Monster(CardId.Patron))
                && Bot.Hand.Any(c => c.IsCode(CardId.Patron, CardId.Jupredo, CardId.Vidolium, CardId.Medius)));
            AddExecutor(ExecutorType.Activate, CardId.Knight, () => Ready() && ActivateDescription == Util.GetStringId(CardId.Knight, 1)
                && Monster(CardId.Patron) && Grave(CardId.Jupredo) && Monster(CardId.Jupredo) && !Monster(CardId.Varudras));
            AddExecutor(ExecutorType.Summon, CardId.Patron, () => !Monster(CardId.Patron) && (Monster(CardId.Medius) || Monster(CardId.Elara)
                || Monster(CardId.Amalthe) || Hand(CardId.Drastea)));
            AddExecutor(ExecutorType.SpSummon, CardId.Diactorus, () => !Used(CardId.Graflareio, 1) && Pair(4, CardId.Medius, CardId.Elara, CardId.Amalthe));
            AddExecutor(ExecutorType.SpellSet, CardId.Destruction, () => !Bot.HasInSpellZone(CardId.Destruction));
            FinishRoutes();
        }

        // Recompute the route for each offer. An equipped Dragon has two
        // competing quick effects if D.O.O.M.D.U.R.G. is attached.
        private bool SmallDragon()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Doomdurg, 1)) return FireCommand();
            if (ActivateDescription != Util.GetStringId(Card.Id, 1))
                return Card.IsCode(CardId.Elara) || DefaultCheckWhetherBotCanSearch();
            return Card.EquipCards.Count > 0 && (Duel.Player == 1 || !Used(CardId.Graflareio, 1)
                && Bot.GetFaceupMonsters().Count(c => c.Level == 4) < 2);
        }

        private bool Overlay(int id)
        {
            ClientCard material = Bot.GetFaceupMonsters().FirstOrDefault(c => c.CurrentCode == id);
            if (material == null) return false;
            AI.SelectMaterials(material);
            return true;
        }

        private bool OverlayGraflareio()
        {
            if (Used(CardId.Graflareio, 1) || Monster(CardId.Graflareio) || !DefaultCheckWhetherBotCanSearch()) return false;
            return Overlay(CardId.Diactorus) || (Grave(CardId.Amalthe) && !Monster(CardId.Champion)
                && !Accessible(CardId.Destruction) && Overlay(CardId.Drastrius));
        }

        // Change + one spare: keep Raiders unused until Jupredo has
        // become Clockwork Knight. Its Xyz-only lock would prevent the Link.
        private bool ClockworkLine()
        {
            return Grave(CardId.Change) && Used(CardId.Amalthe, 0) && !Grave(CardId.Drastea) && !Used(CardId.Patron, 1)
                && !Monster(CardId.Knight) && Bot.HasInExtra(CardId.Knight) && Bot.Hand.Any(c => !c.IsCode(CardId.Raiders, CardId.Drastea));
        }

        // Detaching A.D.R.A.S.T.E.I.A. from the Drastrius stack lets it
        // destroy Graflareio, recover Amalthe and trigger Elara from Deck.
        private bool AmaltheBridge()
        {
            return Grave(CardId.Amalthe) && Grave(CardId.Adrasteia) && !Grave(CardId.Change)
                && Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Graflareio) && c.Overlays.Contains(CardId.Drastrius))
                && Bot.LifePoints > 500 && Searchable(CardId.Elara);
        }

        private bool EquippedDrastea()
        {
            return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Drastea)
                && c.EquipCards.Any(e => e.IsCode(CardId.Doomdurg))
                && c.EquipCards.Any(e => e.IsCode(CardId.Jupredo)));
        }

        private bool CommandPair()
        {
            return Monster(CardId.Elara) && Monster(CardId.Amalthe) && Grave(CardId.Drastea)
                && Accessible(CardId.Doomdurg) && !Accessible(CardId.Destruction);
        }

        private bool UseAdrasteia()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave && EquippedDrastea() && Bot.HasInExtra(CardId.Jupiter))
                return Bot.LifePoints > 800;
            if (Card.Location == CardLocation.Grave && AmaltheBridge()) return true;
            if (Card.Location == CardLocation.Grave && ClockworkLine() && Monster(CardId.Graflareio))
                return Bot.LifePoints > 500 && Grave(CardId.Amalthe);
            if (Card.Location == CardLocation.Grave)
                return Bot.GetFaceupMonsters().Any(c => c.IsCode(CardId.Patron, CardId.Jupredo) &&
                    Bot.LifePoints > 100 * Math.Max(c.Level, c.Rank))
                    && (Grave(CardId.Elara) || Grave(CardId.Drastea) || Grave(CardId.Amalthe));
            if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
                return Card.EquipTarget != null && Card.EquipTarget.IsCode(CardId.Patron, CardId.Jupredo, CardId.Graflareio)
                    && (Grave(CardId.Elara) || Grave(CardId.Drastea) || Grave(CardId.Amalthe) || Hand(CardId.Elara) || Hand(CardId.Amalthe));
            return !Field(CardId.Adrasteia) && (Monster(CardId.Elara) || Monster(CardId.Amalthe) || Monster(CardId.Patron) || Monster(CardId.Drastea));
        }

        private bool PatronEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return DefaultCheckWhetherBotCanSearch();
            if (Monster(CardId.Knight) || Monster(CardId.Champion)) return Monster(CardId.Jupredo);
            return Monster(CardId.Medius) || !Monster(CardId.Graflareio) && !Grave(CardId.Adrasteia)
                && (Monster(CardId.Elara) || Monster(CardId.Amalthe) || Monster(CardId.Drastea));
        }

        private bool UseRaiders()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return EnemyMonster();
            if (Card.Location == CardLocation.Hand || Card.IsFacedown()) return !Field(CardId.Raiders);
            if (Monster(CardId.Knight)) return Monster(CardId.Jupiter) && Field(CardId.Patron);
            if (Monster(CardId.Jupiter) && Monster(CardId.Jupredo) && Field(CardId.Graflareio))
                return !Field(CardId.Patron) && Bot.HasInDeck(CardId.Jupredo);
            if (Monster(CardId.Graflareio) || Field(CardId.Jupredo) || Hand(CardId.Jupredo)) return true;
            if (Monster(CardId.Champion) || Monster(CardId.Drastrius) || Monster(CardId.Drastea)) return false;
            return Hand(CardId.Patron) || Hand(CardId.Amalthe) || Hand(CardId.Elara) || Hand(CardId.Destruction)
                || Monster(CardId.Elara) && !Accessible(CardId.Adrasteia) && !Hand(CardId.Drastea)
                || Monster(CardId.Amalthe) && !Hand(CardId.Drastea);
        }

        private bool ChampionEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn && ActivateDescription < 0 || ActivateDescription == Util.GetStringId(CardId.Champion, 2))
                return EnemyBoard() || Monster(CardId.Jupiter) && Monster(CardId.Drastea) && Field(CardId.Doomdurg);
            return Searchable(CardId.Regulus);
        }

        private bool DrasteaEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Doomdurg, 1)) return FireCommand();
            if (Card.Location == CardLocation.Hand && Monster(CardId.Knight) && Monster(CardId.Jupiter)
                && Monster(CardId.Amalthe) && !Monster(CardId.Champion) && Grave(CardId.Elara)) return false;
            if (Card.Location == CardLocation.Hand)
                return Bot.GetSpells().Any(c => c.IsFaceup() && c.IsCode(CardId.Patron, CardId.Jupredo, CardId.Diactorus, CardId.Graflareio))
                    || Monster(CardId.Amalthe) || Monster(CardId.Patron) || Monster(CardId.Elara) && !Accessible(CardId.Adrasteia)
                    || Monster(CardId.Graflareio) && !Accessible(CardId.Raiders) || Field(CardId.Raiders) && !Monster(CardId.Drastrius);
            if (Card.EquipCards.Count == 0 || Monster(CardId.Drastrius)) return false;
            if (Duel.Player == 1) return EnemyMonster() || Respond() || Duel.Phase == DuelPhase.End;
            if (EquippedDrastea() && Bot.HasInExtra(CardId.Jupiter) && (Card.EquipCards.Count >= 3
                || Grave(CardId.Adrasteia) && Bot.LifePoints > 800 && !Used(CardId.Adrasteia, 1))) return false;
            if (Card.EquipCards.Any(c => c.IsCode(CardId.Adrasteia))) return true;
            // Save Drastea for Jupiter when Change can summon Jupredo.
            // D.O.O.M.D.U.R.G. can still chain to destroy Change itself.
            if (ChangeInChain() && Hand(CardId.Jupredo) && Grave(CardId.Adrasteia)
                && Bot.HasInExtra(CardId.Jupiter) && Bot.LifePoints > 800 && !EnemyMonster()) return false;
            // Stack the command above the Xyz effect and the Change activation.
            if (ChangeInChain()) return Bot.Hand.Count > 0 && !Used(CardId.Jupredo, 2) && Bot.HasInDeck(CardId.Jupredo);
            return EnemyMonster() || Accessible(CardId.Destruction) && !Used(CardId.Jupredo, 2);
        }

        private bool FireCommand()
        {
            if (ChangeInChain()) return true;
            if (Duel.Player == 0 && EquippedDrastea() && Bot.HasInExtra(CardId.Jupiter)) return false;
            if (Duel.Player == 1) return Field(CardId.Raiders) && !Used(CardId.Raiders, 0) && EnemyMonster();
            return Bot.GetSpells().Any(c => c.IsCode(CardId.Jupredo) && c.IsFaceup()) && !Used(CardId.Jupredo, 2);
        }

        private bool DrastriusEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Doomdurg, 1)) return FireCommand();
            if (ActivateDescription == Util.GetStringId(CardId.Drastrius, 1)) return Respond();
            return EnemyMonster();
        }

        private bool UseDestruction()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Monster(CardId.Drastea) || Monster(CardId.Drastrius)
                || Monster(CardId.Jupiter) || Monster(CardId.Elara) && Monster(CardId.Amalthe) && Grave(CardId.Drastea);
            return Duel.Player == 1 && (Monster(CardId.Drastrius) || Monster(CardId.Diactorus) || Monster(CardId.Graflareio));
        }

        private bool UseChange()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return true;
            if (Duel.Player == 1 || Duel.GetCurrentChainCard() != null) return false;
            if (CommandPair()) return true;
            if (Monster(CardId.Drastea) || Monster(CardId.Drastrius))
                return (Field(CardId.Doomdurg) || Bot.GetFaceupMonsters().Any(c => c.Overlays.Contains(CardId.Doomdurg)))
                    && !Accessible(CardId.Destruction);
            return !Monster(CardId.Elara) && !Monster(CardId.Amalthe) && !Monster(CardId.Graflareio)
                && !Monster(CardId.Champion) && !Hand(CardId.Elara) && !Hand(CardId.Amalthe);
        }

        private bool UseTerminus()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Enemy.BattlingMonster != null;
            if (!DefaultCheckWhetherBotCanSearch() || Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1
                && Bot.HasAttackingMonster()) return false;
            return Bot.GetMonsterCount() == 0 || Bot.ExtraDeck.Any(c => c.IsCode(CardId.Jupredo) && c.IsFaceup());
        }

        private bool VidoliumEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Extra) return DefaultCheckWhetherBotCanSearch();
            return Grave(CardId.Patron) && (Monster(CardId.Medius) || Monster(CardId.Knight) || Monster(CardId.Champion)) || Grave(CardId.Jupredo) || Hand(CardId.Jupredo) || Hand(CardId.Patron);
        }

        private bool UseVidolia()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown()) return !Field(CardId.Vidolia);
            return Bot.Hand.Any(c => !c.IsCode(CardId.Destruction, CardId.Drastea)) && Bot.HasInDeck(CardId.Jupredo)
                && (Monster(CardId.Jupredo) || !Monster(CardId.Varudras));
        }

        private bool JupredoEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Extra) return DefaultCheckWhetherBotCanSearch();
            if (Card.Location == CardLocation.Hand)
                return !Field(CardId.Jupredo) && !Monster(CardId.Graflareio) && (Accessible(CardId.Raiders) && !Used(CardId.Raiders, 0)
                    || EnemyBoard() && (Hand(CardId.Patron) || Hand(CardId.Amalthe) || Hand(CardId.Elara)) && !Monster(CardId.Champion));
            if (Card.Location == CardLocation.SpellZone)
                return !Accessible(CardId.Raiders) && EnemyBoard() && (Hand(CardId.Patron) || Hand(CardId.Amalthe) || Hand(CardId.Elara));
            if (Card.Location == CardLocation.MonsterZone)
                return !Monster(CardId.Knight) && !EquippedDrastea() && Bot.GetFaceupMonsters().Count(c => c.Level == 10) < 2 && !Grave(CardId.Adrasteia)
                    && !Accessible(CardId.Vidolia) && Bot.Deck.Count > 5;
            return false;
        }

        private bool JupiterOverlay()
        {
            ClientCard target = Bot.GetFaceupMonsters().FirstOrDefault(c => c.EquipCards.Count >= 3
                && c.IsCode(CardId.Drastea, CardId.Jupiter) && !c.EquipCards.Any(x => x.IsCode(CardId.Destruction)));
            if (target == null) return false;
            AI.SelectMaterials(target);
            return true;
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = RouteLink();
            if (link != null)
            {
                if (desc == Util.GetStringId(CardId.Graflareio, 3))
                {
                    // With a spare card, Raiders should break Graflareio and
                    // summon a second body. Elara alone needs Patron first.
                    bool shortElara = Grave(CardId.Adrasteia) && !Grave(CardId.Amalthe) && !Grave(CardId.Patron)
                        && Bot.Hand.All(c => c.IsCode(CardId.Raiders));
                    if (AmaltheBridge() && Hand(CardId.Change) && !EnemyBoard()) return false;
                    return EnemyBoard() || shortElara || !Accessible(CardId.Raiders) || Used(CardId.Raiders, 0);
                }
                if (desc == Util.GetStringId(CardId.Jupredo, 3)) return EnemyBoard();
                if (desc == Util.GetStringId(CardId.Varudras, 3) || desc == Util.GetStringId(CardId.Jupiter, 3))
                    return EnemyBoard();
                if (desc == Util.GetStringId(CardId.Diactorus, 2) || desc == Util.GetStringId(CardId.Drastrius, 2))
                    return EnemyMonster();
                if (desc == Util.GetStringId(CardId.Drastea, 2)) return true;
                if (desc == Util.GetStringId(CardId.Change, 2))
                    return Hand(CardId.Elara) || Hand(CardId.Amalthe) || Hand(CardId.Drastea) && !Monster(CardId.Drastea)
                        || Hand(CardId.Jupredo) && Monster(CardId.Drastea) && Grave(CardId.Adrasteia);
                if (desc == Util.GetStringId(CardId.Terminus, 2)) return DefaultCheckWhetherBotCanSearch();
                if (desc == Util.GetStringId(CardId.Jupredo, 4))
                    return Bot.Hand.Any(c => !c.IsCode(CardId.Destruction, CardId.Drastea, CardId.Regulus));
            }
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null)
            {
                if (link.IsActivateCode(CardId.Raiders) && Monster(CardId.Knight) && Monster(CardId.Jupiter) && options.Contains(1190))
                    return options.IndexOf(1190);
                if (link.IsActivateCode(CardId.Raiders, CardId.Medius, CardId.Vidolia) && options.Contains(1152))
                    return options.IndexOf(1152);
                if (link.IsActivateCode(CardId.Vidolium) && options.Contains(Util.GetStringId(CardId.Vidolium, 1)))
                    return options.IndexOf(Util.GetStringId(CardId.Vidolium, 1));
                if (link.IsActivateCode(CardId.Champion) && options.Contains(Util.GetStringId(CardId.Champion, 4)))
                    return options.IndexOf(Util.GetStringId(CardId.Champion, 4));
                if (link.IsActivateCode(CardId.Diactorus) && options.Contains(1190)) return options.IndexOf(1190);
            }
            return base.OnSelectOption(options);
        }

        // Prompt ownership follows the real activation / solving link. This
        // also handles a destroyed equipped Patron and granted Command effects.
        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0) return null;
            if (cards.All(c => c.Location == CardLocation.Overlay))
            {
                if (source == CardId.Graflareio) return Prefer(cards, min, max, CardId.Adrasteia, CardId.Medius, CardId.Diactorus);
                if (source == CardId.Drastrius) return Prefer(cards, min, max, CardId.Drastea, CardId.Adrasteia, CardId.Jupredo);
                if (source == CardId.Jupiter) return Prefer(cards, min, max, CardId.Drastea, CardId.Jupredo, CardId.Jupiter);
                return null;
            }
            ChainInfo link = RouteLink();
            if (link != null && link.ActivateDescription == Util.GetStringId(CardId.Doomdurg, 1) && hint == HintMsg.Destroy)
                return Duel.Player == 1 ? Prefer(cards, min, max, CardId.Raiders, CardId.Jupredo, CardId.Patron)
                    : Prefer(cards, min, max, CardId.Change, CardId.Jupredo, CardId.Raiders, CardId.Patron);

            switch (source)
            {
                case CardId.Elara:
                    if (hint == HintMsg.Set)
                    {
                        if (Grave(CardId.Drastea) && !Accessible(CardId.Doomdurg)) return Prefer(cards, min, max, CardId.Doomdurg, CardId.Destruction);
                        if (!Accessible(CardId.Adrasteia)) return Prefer(cards, min, max, CardId.Adrasteia, CardId.Raiders, CardId.Destruction);
                        return Prefer(cards, min, max, CardId.Destruction, CardId.Raiders, CardId.Change);
                    }
                    return Prefer(cards, min, max, CardId.Diactorus);
                case CardId.Amalthe:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Diactorus);
                    if (link != null && link.HasLocation(CardLocation.Grave) && Grave(CardId.Change)
                        && Bot.GetMonsterCount() == 0) return Prefer(cards, min, max, CardId.Elara, CardId.Drastea);
                    if (Hand(CardId.Drastea)) return Prefer(cards, min, max, CardId.Jupredo, CardId.Elara, CardId.Patron);
                    return Prefer(cards, min, max, CardId.Drastea, CardId.Elara, CardId.Jupredo);
                case CardId.Drastea:
                    if (hint == HintMsg.Destroy && Monster(CardId.Knight) && Monster(CardId.Jupiter))
                        return Prefer(cards, min, max, CardId.Adrasteia, CardId.Patron, CardId.Graflareio);
                    if (hint == HintMsg.Destroy)
                        return Prefer(cards, min, max, CardId.Patron, CardId.Graflareio, CardId.Jupredo, CardId.Diactorus, CardId.Amalthe, CardId.Elara, CardId.Raiders);
                    if (hint == HintMsg.Equip)
                        return !Monster(CardId.Champion) && !Used(CardId.Graflareio, 1) && Grave(CardId.Amalthe)
                            ? Prefer(cards, min, max, CardId.Adrasteia, CardId.Doomdurg)
                            : Prefer(cards, min, max, CardId.Doomdurg, CardId.Adrasteia);
                    return Prefer(cards, min, max, CardId.Drastrius);
                case CardId.Diactorus:
                    if (hint == HintMsg.OperateCard) return Prefer(cards, min, max, CardId.Adrasteia, CardId.Doomdurg);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Patron, CardId.Jupredo, CardId.Amalthe, CardId.Elara);
                case CardId.Graflareio:
                    if (hint == HintMsg.Destroy)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Graflareio);
                    if (hint == HintMsg.AddToHand && AmaltheBridge() && !Accessible(CardId.Change))
                        return Prefer(cards, min, max, CardId.Change, CardId.Raiders);
                    if (hint == HintMsg.AddToHand)
                        return Accessible(CardId.Raiders) ? Prefer(cards, min, max, CardId.Change, CardId.Destruction, CardId.Doomdurg)
                            : Prefer(cards, min, max, CardId.Raiders, CardId.Change, CardId.Destruction);
                    if (Monster(CardId.Amalthe) && Grave(CardId.Drastea) && Hand(CardId.Change))
                        return Prefer(cards, min, max, CardId.Elara, CardId.Patron);
                    if (Monster(CardId.Elara) && Grave(CardId.Medius)) return Prefer(cards, min, max, CardId.Amalthe, CardId.Patron);
                    if (Used(CardId.Patron, 1) || ClockworkLine()) return Prefer(cards, min, max, CardId.Jupredo, CardId.Amalthe, CardId.Elara);
                    return Prefer(cards, min, max, CardId.Patron, CardId.Jupredo, CardId.Elara, CardId.Amalthe);
                case CardId.Adrasteia:
                    if (hint == HintMsg.SpSummon && (ClockworkLine() || Grave(CardId.Graflareio) && Grave(CardId.Drastea)
                        && Hand(CardId.Change) && !Monster(CardId.Elara))) return Prefer(cards, min, max, CardId.Amalthe, CardId.Elara);
                    if (hint == HintMsg.SpSummon)
                        return Grave(CardId.Drastea) ? Prefer(cards, min, max, CardId.Drastea, CardId.Elara, CardId.Amalthe)
                            : Prefer(cards, min, max, CardId.Elara, CardId.Amalthe, CardId.Drastea);
                    if (link != null && link.HasLocation(CardLocation.Grave))
                    {
                        var safe = cards.Where(c => c.Controller == 0 &&
                            Bot.LifePoints > 100 * Math.Max(c.Level, c.Rank)).ToList();
                        if (EquippedDrastea()) return Prefer(safe, min, max, CardId.Drastea);
                        if (ClockworkLine() || AmaltheBridge()) return Prefer(safe, min, max, CardId.Graflareio, CardId.Patron, CardId.Jupredo);
                        return Prefer(safe, min, max, CardId.Patron, CardId.Jupredo);
                    }
                    return Prefer(cards, min, max, CardId.Elara, CardId.Amalthe, CardId.Patron, CardId.Drastea);
                case CardId.Doomdurg:
                    return Prefer(cards, min, max, CardId.Drastea, CardId.Drastrius, CardId.Elara);
                case CardId.Patron:
                    if (hint == HintMsg.Target) return Prefer(cards, min, max, CardId.Medius, CardId.Jupredo, CardId.Elara, CardId.Amalthe, CardId.Drastea);
                    if (Monster(CardId.Knight) && hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Destruction, CardId.Change);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Diactorus, CardId.Drastrius, CardId.Jupiter);
                    if (Monster(CardId.Graflareio) || Monster(CardId.Jupiter) && Monster(CardId.Jupredo))
                        return Prefer(cards, min, max, CardId.Raiders, CardId.Change);
                    if (!Monster(CardId.Elara) && !Monster(CardId.Drastea) && !Monster(CardId.Amalthe))
                        return Prefer(cards, min, max, CardId.Elara, CardId.Amalthe);
                    if (Field(CardId.Raiders) && !Used(CardId.Raiders, 0)) return Prefer(cards, min, max, CardId.Jupredo, CardId.Change);
                    return Prefer(cards, min, max, CardId.Change, CardId.Destruction, CardId.Drastea);
                case CardId.Raiders:
                    if (link != null && link.HasLocation(CardLocation.Grave)) return Threat(cards, min, max);
                    if (hint == HintMsg.Destroy && Monster(CardId.Knight) && Monster(CardId.Jupiter))
                        return Prefer(cards.Where(c => c.Location == CardLocation.SpellZone).ToList(), min, max, CardId.Patron);
                    if (hint == HintMsg.Destroy)
                        return Prefer(cards, min, max, CardId.Graflareio, CardId.Jupredo, CardId.Patron, CardId.Destruction, CardId.Amalthe, CardId.Elara);
                    if (Monster(CardId.Knight) && Monster(CardId.Jupiter)) return Prefer(cards, min, max, CardId.Drastea, CardId.Elara);
                    if (Monster(CardId.Jupiter) && Monster(CardId.Jupredo)) return Prefer(cards, min, max, CardId.Jupredo);
                    return Grave(CardId.Amalthe) || Grave(CardId.Medius) ? Prefer(cards, min, max, CardId.Elara, CardId.Amalthe, CardId.Jupredo)
                        : Prefer(cards, min, max, CardId.Amalthe, CardId.Elara, CardId.Jupredo);
                case CardId.Change:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Destruction, CardId.Drastea, CardId.Raiders);
                    if (hint == HintMsg.SpSummon && Monster(CardId.Drastea) && Grave(CardId.Adrasteia))
                        return Prefer(cards, min, max, CardId.Jupredo, CardId.Amalthe, CardId.Elara);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Amalthe, CardId.Elara, CardId.Drastea);
                    var deck = cards.Where(c => c.Location == CardLocation.Deck).ToList();
                    int[] order = Monster(CardId.Drastea) || Monster(CardId.Drastrius) || CommandPair()
                        ? new[] { CardId.Destruction, CardId.Patron, CardId.Elara, CardId.Amalthe } : new[] { CardId.Patron, CardId.Amalthe, CardId.Elara };
                    if (!CommandPair() && !Monster(CardId.Drastea) && !Monster(CardId.Drastrius) && Bot.Hand.Count > 0 && Bot.HasInExtra(CardId.Knight)
                        && Searchable(CardId.Elara) && !Used(CardId.Amalthe, 0))
                        order = new[] { CardId.Amalthe, CardId.Patron, CardId.Elara };
                    return Prefer(deck, min, max, order) ?? Prefer(cards, min, max, order);
                case CardId.Destruction:
                    if (cards.Any(c => c.Location == CardLocation.Deck))
                        return Prefer(cards, min, max, CardId.Jupredo, CardId.Patron, CardId.Elara);
                    return Prefer(cards, min, max, CardId.Drastrius, CardId.Drastea, CardId.Diactorus, CardId.Graflareio, CardId.Jupiter, CardId.Elara);
                case CardId.Regulus:
                    return Prefer(cards, min, max, CardId.Patron, CardId.Graflareio, CardId.Diactorus, CardId.Jupredo, CardId.Regulus);
                case CardId.Champion:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, CardId.Regulus);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Doomdurg);
                case CardId.Terminus:
                    if (hint == HintMsg.AddToHand)
                        return Grave(CardId.Jupredo) || Monster(CardId.Knight) || Monster(CardId.Champion) ? Prefer(cards, min, max, CardId.Vidolium, CardId.Medius)
                            : Prefer(cards, min, max, CardId.Medius, CardId.Vidolium);
                    if (Monster(CardId.Knight) || Monster(CardId.Champion) && Grave(CardId.Drastea))
                        return Prefer(cards, min, max, CardId.Patron, CardId.Jupredo);
                    return Prefer(cards.Where(c => c.Location == CardLocation.Extra).ToList(), min, max, CardId.Jupredo)
                        ?? Prefer(cards, min, max, CardId.Patron, CardId.Jupredo);
                case CardId.Knight:
                    return hint == HintMsg.SpSummon ? Prefer(cards, min, max, CardId.Jupredo) : Prefer(cards, min, max, CardId.Patron);
                case CardId.Medius:
                    if (hint == HintMsg.ToDeck) return Prefer(cards.Where(c => c.Location == CardLocation.Hand).ToList(),
                        min, max, CardId.Vidolium, CardId.Medius, CardId.Patron, CardId.Jupredo);
                    return Grave(CardId.Patron) ? Prefer(cards, min, max, CardId.Vidolium, CardId.Patron) : Prefer(cards, min, max, CardId.Patron);
                case CardId.Vidolium:
                    if (hint == HintMsg.SpSummon)
                        return Monster(CardId.Medius) || Monster(CardId.Knight) ? Prefer(cards, min, max, CardId.Patron, CardId.Jupredo) : Prefer(cards, min, max, CardId.Jupredo, CardId.Patron);
                    return Monster(CardId.Jupredo) || Monster(CardId.Knight) || Monster(CardId.Champion) ? Prefer(cards, min, max, CardId.Vidolia, CardId.Jupredo) : Prefer(cards, min, max, CardId.Jupredo, CardId.Vidolia);
                case CardId.Vidolia:
                case CardId.Jupredo:
                    if (hint == HintMsg.Confirm || hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Jupiter);
                    if (hint == HintMsg.OperateCard) return Prefer(cards, min, max, CardId.Jupredo, CardId.Patron);
                    if (hint == HintMsg.Remove || hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, CardId.Terminus, CardId.Vidolia, CardId.Patron, CardId.Amalthe, CardId.Elara, CardId.Adrasteia, CardId.Raiders,
                            CardId.Jupredo, CardId.Medius, CardId.Change, CardId.Doomdurg, _CardId.AshBlossom, _CardId.InfiniteImpermanence, _CardId.CalledByTheGrave);
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max)
                        ?? Prefer(cards.Where(c => c.Location == CardLocation.Hand).ToList(), min, max, CardId.Patron, CardId.Amalthe, CardId.Elara);
                    if (Monster(CardId.Jupiter) && Monster(CardId.Jupredo))
                        return Prefer(cards, min, max, CardId.Vidolia, CardId.Terminus);
                    if (Monster(CardId.Knight) || Grave(CardId.Drastea) && Accessible(CardId.Destruction))
                        return Prefer(cards, min, max, CardId.Terminus, CardId.Vidolia);
                    if (!Used(CardId.Raiders, 0) || !Monster(CardId.Drastrius))
                        return Prefer(cards, min, max, Used(CardId.Patron, 1) ? CardId.Destruction : CardId.Change, CardId.Destruction, CardId.Terminus);
                    return Prefer(cards, min, max, CardId.Terminus, CardId.Vidolia, CardId.Destruction);
                case CardId.Jupiter:
                    if (hint == HintMsg.Equip)
                    {
                        int equips = cards.Count(c => c.Controller == 0 && c.IsCode(CardId.Doomdurg, CardId.Adrasteia));
                        return Prefer(cards, Math.Max(min, Math.Min(max, equips)), max, CardId.Doomdurg, CardId.Adrasteia);
                    }
                    if (hint == HintMsg.SpSummon && Field(CardId.Patron) && Field(CardId.Graflareio))
                        return Prefer(cards, min, max, CardId.Jupredo, CardId.Drastea);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, CardId.Drastea, CardId.Elara, CardId.Amalthe, CardId.Patron);
                    return Threat(cards, min, max);
                case CardId.Varudras:
                case CardId.Drastrius:
                    return Threat(cards, min, max);
            }
            return null;
        }
    }
}
