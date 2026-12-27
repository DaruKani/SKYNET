using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("DoomZ", "AI_DoomZ")]
    public class DoomZExecutor : RouteExecutor
    {
        private const int Elara = 54265980, Amalthe = 28877382, Drastea = 92472273;
        private const int Patron = 81650695, Medius = 97556336, Jupredo = 43871165;
        private const int Vidolium = 70488851, Vidolia = 51669847, Terminus = 25661743;
        private const int Adrasteia = 84054556, Doomdurg = 68831625, Change = 38007649;
        private const int Raiders = 32442017, Destruction = 80320877, Regulus = 10604644;
        private const int Diactorus = 31010081, Graflareio = 65848113, Drastrius = 95626382;
        private const int Jupiter = 68231287, Varudras = 70636044, Knight = 41739381;
        private const int Merrymaker = 48285768, Champion = 11132674;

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
            return Duel.CurrentChainInfo.Any(c => c.ActivatePlayer == 0 && c.IsActivateCode(Change)
                && !c.HasLocation(CardLocation.Grave));
        }

        private bool EnemyMonster()
        {
            return Enemy.GetFaceupMonsters().Count > 0;
        }

        public DoomZExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Drastrius, DrastriusEffect);
            AddExecutor(ExecutorType.Activate, Drastea, () => Ready() && ChangeInChain()
                && ActivateDescription == Util.GetStringId(Drastea, 1) && DrasteaEffect());
            AddExecutor(ExecutorType.Activate, Varudras, () => Ready() && (Respond()
                || (Card.Location == CardLocation.Grave || Bot.BattlingMonster == Card) && EnemyBoard()));
            AddExecutor(ExecutorType.Activate, Regulus, () => Ready() && Card.Location == CardLocation.MonsterZone && Respond());
            AddExecutor(ExecutorType.Activate, Destruction, UseDestruction);

            AddExecutor(ExecutorType.Summon, Elara, () => !Monster(Elara));
            AddExecutor(ExecutorType.Summon, Amalthe, () => !Monster(Amalthe) && !Monster(Elara));
            AddExecutor(ExecutorType.Activate, Elara, SmallDragon);
            AddExecutor(ExecutorType.Activate, Amalthe, SmallDragon);
            AddExecutor(ExecutorType.Activate, Diactorus, () => Ready() && (Card.Location == CardLocation.Grave
                || EnemyMonster() && (Hand(Patron) || Hand(Amalthe) || Hand(Jupredo))));
            AddExecutor(ExecutorType.SpSummon, Graflareio, OverlayGraflareio);
            AddExecutor(ExecutorType.Activate, Graflareio, () => Ready() && (Card.Location == CardLocation.Grave
                || DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, Adrasteia, UseAdrasteia);
            AddExecutor(ExecutorType.Activate, Patron, PatronEffect);
            AddExecutor(ExecutorType.Activate, Medius, () => Ready() && Card.Location == CardLocation.MonsterZone);
            AddExecutor(ExecutorType.SpSummon, Knight, () => ClockworkLine() && !Used(Raiders, 0) && Overlay(Jupredo));
            AddExecutor(ExecutorType.Activate, Jupredo, JupredoEffect);
            AddExecutor(ExecutorType.Activate, Vidolium, VidoliumEffect);
            AddExecutor(ExecutorType.Activate, Raiders, UseRaiders);
            AddExecutor(ExecutorType.SpSummon, Merrymaker, () => !Monster(Champion) && Pair(4, Elara, Amalthe, Medius));
            AddExecutor(ExecutorType.Activate, Merrymaker, () => Ready() && Duel.Player == 1
                && ActivateDescription == Util.GetStringId(Merrymaker, 1) && (Util.IsChainTarget(Card) || EnemyMonster()));
            AddExecutor(ExecutorType.SpSummon, Champion, () => Overlay(Merrymaker));
            AddExecutor(ExecutorType.Activate, Champion, ChampionEffect);
            AddExecutor(ExecutorType.Activate, Regulus, () => Ready() && Card.Location == CardLocation.Hand
                && !Monster(Regulus) && !Monster(Patron) && !Monster(Graflareio));
            AddExecutor(ExecutorType.Activate, Drastea, DrasteaEffect);
            AddExecutor(ExecutorType.Activate, Doomdurg, () => Ready() && (Card.Location == CardLocation.Hand || Card.IsFacedown())
                && (Monster(Drastea) || Monster(Drastrius)));
            AddExecutor(ExecutorType.Activate, Change, UseChange);

            AddExecutor(ExecutorType.Activate, Terminus, UseTerminus);
            AddExecutor(ExecutorType.Summon, Medius, () => !Monster(Medius));
            AddExecutor(ExecutorType.Activate, Vidolia, UseVidolia);
            AddExecutor(ExecutorType.SpSummon, Varudras, () => Pair(10, Jupredo));
            AddExecutor(ExecutorType.Activate, Jupiter, () => Ready() && (ActivateDescription == Util.GetStringId(Jupiter, 1)
                || Grave(Drastea) || Grave(Elara) || Grave(Amalthe) || EnemyBoard()));
            AddExecutor(ExecutorType.SpSummon, Jupiter, JupiterOverlay);
            AddExecutor(ExecutorType.Activate, Medius, () => Ready() && Card.Location == CardLocation.Grave
                && !Monster(Champion) && (Monster(Elara) || Monster(Amalthe) || Monster(Patron))
                && Bot.Hand.Any(c => c.IsCode(Patron, Jupredo, Vidolium, Medius)));
            AddExecutor(ExecutorType.Activate, Knight, () => Ready() && ActivateDescription == Util.GetStringId(Knight, 1)
                && Monster(Patron) && Grave(Jupredo) && Monster(Jupredo) && !Monster(Varudras));
            AddExecutor(ExecutorType.Summon, Patron, () => !Monster(Patron) && (Monster(Medius) || Monster(Elara)
                || Monster(Amalthe) || Hand(Drastea)));
            AddExecutor(ExecutorType.SpSummon, Diactorus, () => !Used(Graflareio, 1) && Pair(4, Medius, Elara, Amalthe));
            AddExecutor(ExecutorType.SpellSet, Destruction, () => !Bot.HasInSpellZone(Destruction));
            FinishRoutes();
        }

        // Recompute the route for each offer. An equipped Dragon has two
        // competing quick effects if D.O.O.M.D.U.R.G. is attached.
        private bool SmallDragon()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(Doomdurg, 1)) return FireCommand();
            if (ActivateDescription != Util.GetStringId(Card.Id, 1))
                return Card.IsCode(Elara) || DefaultCheckWhetherBotCanSearch();
            return Card.EquipCards.Count > 0 && (Duel.Player == 1 || !Used(Graflareio, 1)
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
            if (Used(Graflareio, 1) || Monster(Graflareio) || !DefaultCheckWhetherBotCanSearch()) return false;
            return Overlay(Diactorus) || (Grave(Amalthe) && !Monster(Champion)
                && !Accessible(Destruction) && Overlay(Drastrius));
        }

        // Change + one spare: keep Raiders unused until Jupredo has
        // become Clockwork Knight. Its Xyz-only lock would prevent the Link.
        private bool ClockworkLine()
        {
            return Grave(Change) && Used(Amalthe, 0) && !Grave(Drastea) && !Used(Patron, 1)
                && !Monster(Knight) && Bot.HasInExtra(Knight) && Bot.Hand.Any(c => !c.IsCode(Raiders, Drastea));
        }

        private bool UseAdrasteia()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave && ClockworkLine() && Monster(Graflareio))
                return Bot.LifePoints > 500 && Grave(Amalthe);
            if (Card.Location == CardLocation.Grave)
                return Bot.GetFaceupMonsters().Any(c => c.IsCode(Patron, Jupredo) &&
                    Bot.LifePoints > 100 * Math.Max(c.Level, c.Rank))
                    && (Grave(Elara) || Grave(Drastea) || Grave(Amalthe));
            if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
                return Card.EquipTarget != null && Card.EquipTarget.IsCode(Patron, Jupredo, Graflareio)
                    && (Grave(Elara) || Grave(Drastea) || Grave(Amalthe) || Hand(Elara) || Hand(Amalthe));
            return !Field(Adrasteia) && (Monster(Elara) || Monster(Amalthe) || Monster(Patron) || Monster(Drastea));
        }

        private bool PatronEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return DefaultCheckWhetherBotCanSearch();
            if (Monster(Knight)) return Monster(Jupredo);
            return Monster(Medius) || !Monster(Graflareio) && !Grave(Adrasteia)
                && (Monster(Elara) || Monster(Amalthe) || Monster(Drastea));
        }

        private bool UseRaiders()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return EnemyMonster();
            if (Card.Location == CardLocation.Hand || Card.IsFacedown()) return !Field(Raiders);
            if (Monster(Knight)) return Monster(Jupiter) && Field(Patron);
            if (Monster(Graflareio) || Field(Jupredo) || Hand(Jupredo)) return true;
            if (Monster(Champion) || Monster(Drastrius) || Monster(Drastea)) return false;
            return Hand(Patron) || Hand(Amalthe) || Hand(Elara) || Hand(Destruction)
                || Monster(Elara) && !Accessible(Adrasteia) && !Hand(Drastea)
                || Monster(Amalthe) && !Hand(Drastea);
        }

        private bool ChampionEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(Champion, 2))
                return EnemyBoard() || Monster(Jupiter) && Monster(Drastea) && Field(Doomdurg);
            return Searchable(Regulus);
        }

        private bool DrasteaEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(Doomdurg, 1)) return FireCommand();
            if (Card.Location == CardLocation.Hand && Monster(Knight) && Monster(Jupiter)
                && Monster(Amalthe) && !Monster(Champion) && Grave(Elara)) return false;
            if (Card.Location == CardLocation.Hand)
                return Bot.GetSpells().Any(c => c.IsFaceup() && c.IsCode(Patron, Jupredo, Diactorus, Graflareio))
                    || Monster(Amalthe) || Monster(Patron) || Monster(Elara) && !Accessible(Adrasteia)
                    || Monster(Graflareio) && !Accessible(Raiders) || Field(Raiders) && !Monster(Drastrius);
            if (Card.EquipCards.Count == 0 || Monster(Drastrius)) return false;
            if (Duel.Player == 1) return EnemyMonster() || Respond() || Duel.Phase == DuelPhase.End;
            if (Card.EquipCards.Any(c => c.IsCode(Adrasteia))) return true;
            // Stack the command above the Xyz effect and the Change activation.
            if (ChangeInChain()) return Bot.Hand.Count > 0 && !Used(Jupredo, 2) && Bot.HasInDeck(Jupredo);
            return EnemyMonster() || Accessible(Destruction) && !Used(Jupredo, 2);
        }

        private bool FireCommand()
        {
            if (ChangeInChain()) return true;
            if (Duel.Player == 1) return Field(Raiders) && !Used(Raiders, 0) && EnemyMonster();
            return Bot.GetSpells().Any(c => c.IsCode(Jupredo) && c.IsFaceup()) && !Used(Jupredo, 2);
        }

        private bool DrastriusEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(Doomdurg, 1)) return FireCommand();
            if (ActivateDescription == Util.GetStringId(Drastrius, 1)) return Respond();
            return EnemyMonster();
        }

        private bool UseDestruction()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Monster(Drastea) || Monster(Drastrius) || Monster(Jupiter);
            return Duel.Player == 1 && (Monster(Drastrius) || Monster(Diactorus) || Monster(Graflareio));
        }

        private bool UseChange()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return true;
            if (Duel.Player == 1 || Duel.GetCurrentChainCard() != null) return false;
            if (Monster(Drastea) || Monster(Drastrius))
                return (Field(Doomdurg) || Bot.GetFaceupMonsters().Any(c => c.Overlays.Contains(Doomdurg)))
                    && !Accessible(Destruction);
            return !Monster(Elara) && !Monster(Amalthe) && !Monster(Graflareio)
                && !Monster(Champion) && !Hand(Elara) && !Hand(Amalthe);
        }

        private bool UseTerminus()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Grave) return Enemy.BattlingMonster != null;
            if (!DefaultCheckWhetherBotCanSearch() || Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1
                && Bot.HasAttackingMonster()) return false;
            return Bot.GetMonsterCount() == 0 || Bot.ExtraDeck.Any(c => c.IsCode(Jupredo) && c.IsFaceup());
        }

        private bool VidoliumEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Extra) return DefaultCheckWhetherBotCanSearch();
            return Grave(Patron) && (Monster(Medius) || Monster(Knight)) || Grave(Jupredo) || Hand(Jupredo) || Hand(Patron);
        }

        private bool UseVidolia()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown()) return !Field(Vidolia);
            return Bot.Hand.Any(c => !c.IsCode(Destruction, Drastea)) && Bot.HasInDeck(Jupredo)
                && (Monster(Jupredo) || !Monster(Varudras));
        }

        private bool JupredoEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Extra) return DefaultCheckWhetherBotCanSearch();
            if (Card.Location == CardLocation.Hand)
                return !Field(Jupredo) && !Monster(Graflareio) && (Accessible(Raiders) && !Used(Raiders, 0)
                    || EnemyBoard() && (Hand(Patron) || Hand(Amalthe) || Hand(Elara)) && !Monster(Champion));
            if (Card.Location == CardLocation.SpellZone)
                return !Accessible(Raiders) && EnemyBoard() && (Hand(Patron) || Hand(Amalthe) || Hand(Elara));
            if (Card.Location == CardLocation.MonsterZone)
                return !Monster(Knight) && Bot.GetFaceupMonsters().Count(c => c.Level == 10) < 2 && !Grave(Adrasteia)
                    && !Accessible(Vidolia) && Bot.Deck.Count > 5;
            return false;
        }

        private bool JupiterOverlay()
        {
            ClientCard target = Bot.GetFaceupMonsters().FirstOrDefault(c => c.EquipCards.Count >= 3
                && c.IsCode(Drastea, Jupiter) && !c.EquipCards.Any(x => x.IsCode(Destruction)));
            if (target == null) return false;
            AI.SelectMaterials(target);
            return true;
        }

        public override bool OnSelectYesNo(int desc)
        {
            ChainInfo link = RouteLink();
            if (link != null)
            {
                if (desc == Util.GetStringId(Graflareio, 3))
                {
                    // With a spare card, Raiders should break Graflareio and
                    // summon a second body. Elara alone needs Patron first.
                    bool shortElara = Grave(Adrasteia) && !Grave(Amalthe) && !Grave(Patron)
                        && Bot.Hand.All(c => c.IsCode(Raiders));
                    return EnemyBoard() || shortElara || !Accessible(Raiders) || Used(Raiders, 0);
                }
                if (desc == Util.GetStringId(Jupredo, 3)) return EnemyBoard();
                if (desc == Util.GetStringId(Varudras, 3) || desc == Util.GetStringId(Jupiter, 3))
                    return EnemyBoard();
                if (desc == Util.GetStringId(Diactorus, 2) || desc == Util.GetStringId(Drastrius, 2))
                    return EnemyMonster();
                if (desc == Util.GetStringId(Drastea, 2)) return true;
                if (desc == Util.GetStringId(Change, 2))
                    return Hand(Elara) || Hand(Amalthe) || Hand(Drastea) && !Monster(Drastea);
                if (desc == Util.GetStringId(Terminus, 2)) return DefaultCheckWhetherBotCanSearch();
                if (desc == Util.GetStringId(Jupredo, 4))
                    return Bot.Hand.Any(c => !c.IsCode(Destruction, Drastea, Regulus));
            }
            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            ChainInfo link = RouteLink();
            if (link != null)
            {
                if (link.IsActivateCode(Raiders) && Monster(Knight) && Monster(Jupiter) && options.Contains(1190))
                    return options.IndexOf(1190);
                if (link.IsActivateCode(Raiders, Medius, Vidolia) && options.Contains(1152))
                    return options.IndexOf(1152);
                if (link.IsActivateCode(Vidolium) && options.Contains(Util.GetStringId(Vidolium, 1)))
                    return options.IndexOf(Util.GetStringId(Vidolium, 1));
                if (link.IsActivateCode(Champion) && options.Contains(Util.GetStringId(Champion, 4)))
                    return options.IndexOf(Util.GetStringId(Champion, 4));
                if (link.IsActivateCode(Diactorus) && options.Contains(1190)) return options.IndexOf(1190);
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
                if (source == Graflareio) return Prefer(cards, min, max, Adrasteia, Medius, Diactorus);
                if (source == Drastrius) return Prefer(cards, min, max, Drastea, Adrasteia, Jupredo);
                if (source == Jupiter) return Prefer(cards, min, max, Drastea, Jupredo, Jupiter);
                return null;
            }
            ChainInfo link = RouteLink();
            if (link != null && link.ActivateDescription == Util.GetStringId(Doomdurg, 1) && hint == HintMsg.Destroy)
                return Duel.Player == 1 ? Prefer(cards, min, max, Raiders, Jupredo, Patron)
                    : Prefer(cards, min, max, Change, Jupredo, Raiders, Patron);

            switch (source)
            {
                case Elara:
                    if (hint == HintMsg.Set)
                    {
                        if (Grave(Drastea) && !Accessible(Doomdurg)) return Prefer(cards, min, max, Doomdurg, Destruction);
                        if (!Accessible(Adrasteia)) return Prefer(cards, min, max, Adrasteia, Raiders, Destruction);
                        return Prefer(cards, min, max, Destruction, Raiders, Change);
                    }
                    return Prefer(cards, min, max, Diactorus);
                case Amalthe:
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Diactorus);
                    if (link != null && link.HasLocation(CardLocation.Grave) && Grave(Change)
                        && Bot.GetMonsterCount() == 0) return Prefer(cards, min, max, Elara, Drastea);
                    if (Hand(Drastea)) return Prefer(cards, min, max, Jupredo, Elara, Patron);
                    return Prefer(cards, min, max, Drastea, Elara, Jupredo);
                case Drastea:
                    if (hint == HintMsg.Destroy && Monster(Knight) && Monster(Jupiter))
                        return Prefer(cards, min, max, Adrasteia, Patron, Graflareio);
                    if (hint == HintMsg.Destroy)
                        return Prefer(cards, min, max, Patron, Graflareio, Jupredo, Diactorus, Amalthe, Elara, Raiders);
                    if (hint == HintMsg.Equip)
                        return !Monster(Champion) && !Used(Graflareio, 1) && Grave(Amalthe)
                            ? Prefer(cards, min, max, Adrasteia, Doomdurg)
                            : Prefer(cards, min, max, Doomdurg, Adrasteia);
                    return Prefer(cards, min, max, Drastrius);
                case Diactorus:
                    if (hint == HintMsg.OperateCard) return Prefer(cards, min, max, Adrasteia, Doomdurg);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, Patron, Jupredo, Amalthe, Elara);
                case Graflareio:
                    if (hint == HintMsg.Destroy)
                        return Threat(cards, min, max) ?? Prefer(cards, min, max, Graflareio);
                    if (hint == HintMsg.AddToHand)
                        return Accessible(Raiders) ? Prefer(cards, min, max, Change, Destruction, Doomdurg)
                            : Prefer(cards, min, max, Raiders, Change, Destruction);
                    if (Monster(Elara) && Grave(Medius)) return Prefer(cards, min, max, Amalthe, Patron);
                    if (Used(Patron, 1) || ClockworkLine()) return Prefer(cards, min, max, Jupredo, Amalthe, Elara);
                    return Prefer(cards, min, max, Patron, Jupredo, Elara, Amalthe);
                case Adrasteia:
                    if (hint == HintMsg.SpSummon && ClockworkLine()) return Prefer(cards, min, max, Amalthe, Elara);
                    if (hint == HintMsg.SpSummon)
                        return Grave(Drastea) ? Prefer(cards, min, max, Drastea, Elara, Amalthe)
                            : Prefer(cards, min, max, Elara, Amalthe, Drastea);
                    if (link != null && link.HasLocation(CardLocation.Grave))
                    {
                        var safe = cards.Where(c => c.Controller == 0 &&
                            Bot.LifePoints > 100 * Math.Max(c.Level, c.Rank)).ToList();
                        if (ClockworkLine()) return Prefer(safe, min, max, Graflareio, Patron, Jupredo);
                        return Prefer(safe, min, max, Patron, Jupredo);
                    }
                    return Prefer(cards, min, max, Elara, Amalthe, Patron, Drastea);
                case Doomdurg:
                    return Prefer(cards, min, max, Drastea, Drastrius);
                case Patron:
                    if (hint == HintMsg.Target) return Prefer(cards, min, max, Medius, Jupredo, Elara, Amalthe, Drastea);
                    if (Monster(Knight) && hint == HintMsg.AddToHand) return Prefer(cards, min, max, Destruction, Change);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Diactorus, Drastrius, Jupiter);
                    if (Monster(Graflareio)) return Prefer(cards, min, max, Raiders, Change);
                    if (!Monster(Elara) && !Monster(Drastea) && !Monster(Amalthe))
                        return Prefer(cards, min, max, Elara, Amalthe);
                    if (Field(Raiders) && !Used(Raiders, 0)) return Prefer(cards, min, max, Jupredo, Change);
                    return Prefer(cards, min, max, Change, Destruction, Drastea);
                case Raiders:
                    if (link != null && link.HasLocation(CardLocation.Grave)) return Threat(cards, min, max);
                    if (hint == HintMsg.Destroy && Monster(Knight) && Monster(Jupiter))
                        return Prefer(cards.Where(c => c.Location == CardLocation.SpellZone).ToList(), min, max, Patron);
                    if (hint == HintMsg.Destroy)
                        return Prefer(cards, min, max, Graflareio, Jupredo, Patron, Destruction, Amalthe, Elara);
                    if (Monster(Knight) && Monster(Jupiter)) return Prefer(cards, min, max, Drastea, Elara);
                    return Grave(Amalthe) || Grave(Medius) ? Prefer(cards, min, max, Elara, Amalthe, Jupredo)
                        : Prefer(cards, min, max, Amalthe, Elara, Jupredo);
                case Change:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, Destruction, Drastea, Raiders);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Amalthe, Elara, Drastea);
                    var deck = cards.Where(c => c.Location == CardLocation.Deck).ToList();
                    int[] order = Monster(Drastea) || Monster(Drastrius)
                        ? new[] { Destruction, Patron, Elara, Amalthe } : new[] { Patron, Amalthe, Elara };
                    if (!Monster(Drastea) && !Monster(Drastrius) && Bot.Hand.Count > 0 && Bot.HasInExtra(Knight)
                        && Searchable(Elara) && !Used(Amalthe, 0))
                        order = new[] { Amalthe, Patron, Elara };
                    return Prefer(deck, min, max, order) ?? Prefer(cards, min, max, order);
                case Destruction:
                    if (cards.Any(c => c.Location == CardLocation.Deck))
                        return Prefer(cards, min, max, Jupredo, Patron, Elara);
                    return Prefer(cards, min, max, Drastrius, Drastea, Diactorus, Graflareio, Jupiter);
                case Regulus:
                    return Prefer(cards, min, max, Patron, Graflareio, Diactorus, Jupredo, Regulus);
                case Champion:
                    if (hint == HintMsg.AddToHand) return Prefer(cards, min, max, Regulus);
                    return Threat(cards, min, max) ?? Prefer(cards, min, max, Doomdurg);
                case Terminus:
                    if (hint == HintMsg.AddToHand)
                        return Grave(Jupredo) || Monster(Knight) ? Prefer(cards, min, max, Vidolium, Medius)
                            : Prefer(cards, min, max, Medius, Vidolium);
                    if (Monster(Knight)) return Prefer(cards, min, max, Patron, Jupredo);
                    return Prefer(cards.Where(c => c.Location == CardLocation.Extra).ToList(), min, max, Jupredo)
                        ?? Prefer(cards, min, max, Patron, Jupredo);
                case Knight:
                    return hint == HintMsg.SpSummon ? Prefer(cards, min, max, Jupredo) : Prefer(cards, min, max, Patron);
                case Medius:
                    if (hint == HintMsg.ToDeck) return Prefer(cards.Where(c => c.Location == CardLocation.Hand).ToList(),
                        min, max, Vidolium, Medius, Patron, Jupredo);
                    return Grave(Patron) ? Prefer(cards, min, max, Vidolium, Patron) : Prefer(cards, min, max, Patron);
                case Vidolium:
                    if (hint == HintMsg.SpSummon)
                        return Monster(Medius) || Monster(Knight) ? Prefer(cards, min, max, Patron, Jupredo) : Prefer(cards, min, max, Jupredo, Patron);
                    return Monster(Jupredo) || Monster(Knight) ? Prefer(cards, min, max, Vidolia, Jupredo) : Prefer(cards, min, max, Jupredo, Vidolia);
                case Vidolia:
                case Jupredo:
                    if (hint == HintMsg.Confirm || hint == HintMsg.SpSummon) return Prefer(cards, min, max, Jupiter);
                    if (hint == HintMsg.OperateCard) return Prefer(cards, min, max, Jupredo, Patron);
                    if (hint == HintMsg.Remove || hint == HintMsg.XyzMaterial)
                        return Prefer(cards, min, max, Terminus, Vidolia, Patron, Amalthe, Elara, Adrasteia, Raiders,
                            Jupredo, Medius, Change, Doomdurg, _CardId.AshBlossom, _CardId.InfiniteImpermanence, _CardId.CalledByTheGrave);
                    if (hint == HintMsg.Destroy) return Threat(cards, min, max)
                        ?? Prefer(cards.Where(c => c.Location == CardLocation.Hand).ToList(), min, max, Patron, Amalthe, Elara);
                    if (Monster(Knight)) return Prefer(cards, min, max, Terminus, Vidolia);
                    if (!Used(Raiders, 0) || !Monster(Drastrius))
                        return Prefer(cards, min, max, Used(Patron, 1) ? Destruction : Change, Destruction, Terminus);
                    return Prefer(cards, min, max, Terminus, Vidolia, Destruction);
                case Jupiter:
                    if (hint == HintMsg.Equip) return Prefer(cards, min, max, Doomdurg, Adrasteia);
                    if (hint == HintMsg.SpSummon) return Prefer(cards, min, max, Drastea, Elara, Amalthe, Patron);
                    return Threat(cards, min, max);
                case Varudras:
                case Drastrius:
                    return Threat(cards, min, max);
            }
            return null;
        }
    }
}
