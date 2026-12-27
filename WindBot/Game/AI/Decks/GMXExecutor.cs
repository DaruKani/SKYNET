using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("GMX", "AI_GMX")]
    public class GMXExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Selande = 20049870; // GMX Researcher Selande
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int Daneen = 29927283; // Returned Dino Daneen
            public const int Squad = 39706423; // GMX Suppression Squad
            public const int Partner = 2618725; // GMX Partner Selandea
            public const int Chairman = 56034579; // GMX Chairman Kimridge
            public const int Misc = 38572779; // Miscellaneousaurus
            public const int Raptor = 44335251; // Souleating Oviraptor

            // Spell Cards
            public const int CalledByTheGrave = 24224830; // Called by the Grave
            public const int Applied = 18795635; // GMX Applied Experiment #55
            public const int Report = 38984832; // GMX 55th Experiment Report
            public const int Dig = 47325505; // Fossil Dig
            public const int HarpiesFeatherDuster = 18144506; // Harpie's Feather Duster
            public const int Raigeki = 12580477; // Raigeki

            // Trap Cards
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Evolved = 1595137; // Evolved Daneen
            public const int Allos = 56311997; // GMX - ALLOS
            public const int Velox = 82706696; // GMX - VELOX
            public const int Comprex = 75191028; // GMX - COMPREX
            public const int Sheep = 50277355; // Cross-Sheep
            public const int Princess = 2772337; // Promethean Princess, Bestower of Flames
            public const int Wolf = 87871125; // Salamangreat Sunlight Wolf
            public const int Dolkka = 42752141; // Evolzar Dolkka
            public const int Masquerena = 65741786; // I:P Masquerena
            public const int LittleKnight = 29301450; // S:P Little Knight
        }

        private enum TargetPrompt { None, Squad, Allos, Destroy, Banish, Protect, Opponent }
        private TargetPrompt pendingTarget;
        private ClientCard pendingMasquerena;

        public GMXExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, CardId.Dolkka, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, CardId.LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, CardId.Masquerena, MasquerenaEffect);
            AddExecutor(ExecutorType.Activate, CardId.Velox, VeloxEffect);
            AddExecutor(ExecutorType.Activate, CardId.Comprex, () => Enemy.GetMonsterCount() >= Bot.GetMonsterCount());
            AddExecutor(ExecutorType.Activate, CardId.Selande, SelandeEffect);
            AddExecutor(ExecutorType.Activate, CardId.Evolved, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Sheep, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Wolf, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Princess, PrincessEffect);
            AddExecutor(ExecutorType.Summon, CardId.Selande);
            AddExecutor(ExecutorType.Activate, CardId.Squad, SquadEffect);
            AddExecutor(ExecutorType.Activate, CardId.Daneen, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Dig, () => !Hand(CardId.Raptor) && !Field(CardId.Selande) && Searchable(CardId.Raptor));
            AddExecutor(ExecutorType.Summon, CardId.Raptor);
            AddExecutor(ExecutorType.Activate, CardId.Raptor, () => Ready() && (AI.SelectingEffectYn
                || ActivateDescription == Util.GetStringId(CardId.Raptor, 0)));
            AddExecutor(ExecutorType.Activate, CardId.Chairman, () => Card.Location == CardLocation.Hand
                ? !Hand(CardId.Applied) && CanExcavate() && DefaultCheckWhetherBotCanSearch() : Ready());
            AddExecutor(ExecutorType.SpSummon, CardId.Sheep, () => Hand(CardId.Applied) && CanExcavate()
                && !Field(CardId.Sheep) && LinkPair(CardId.Selande, CardId.Evolved));
            AddExecutor(ExecutorType.Activate, CardId.Applied, CanExcavate);
            AddExecutor(ExecutorType.SpSummon, CardId.Princess, () => Grave(CardId.Selande) && LinkPair(CardId.Sheep, CardId.Evolved));
            AddExecutor(ExecutorType.SpSummon, CardId.Wolf, () => LinkPair(CardId.Princess, CardId.Selande));
            AddExecutor(ExecutorType.Activate, CardId.Misc, MiscEffect);
            AddExecutor(ExecutorType.Activate, CardId.Partner, () => Ready() && (Card.Location != CardLocation.Hand
                || Hand(CardId.Daneen) || Grave(CardId.Selande) || Grave(CardId.Chairman) || !Field(CardId.Allos)
                || Duel.Phase == DuelPhase.Main2 && CanExtendDolkka()));
            AddExecutor(ExecutorType.Activate, CardId.Allos, AllosEffect);
            AddExecutor(ExecutorType.SpSummon, CardId.Dolkka, MakeDolkka);
            AddExecutor(ExecutorType.SpSummon, CardId.Masquerena, MakeMasquerena);
            AddExecutor(ExecutorType.Activate, CardId.Report, () => Card.Location == CardLocation.Grave
                ? DefaultCheckWhetherBotCanSearch() : Enemy.GetMonsterCount() > 0
                    && (Duel.Player == 0 || !Field(CardId.Velox) || DefaultOnBecomeTarget()));
            // A Normal Summoned Daneen cannot search. Only commit it if its
            // ignition effect can fuse with a second body, otherwise keep it
            // in hand as Report's Dinosaur on the opponent's turn.
            AddExecutor(ExecutorType.Summon, CardId.Daneen, () => Ready() &&
                Bot.Hand.Concat(Bot.GetFaceupMonsters()).Any(c => c != Card &&
                    c.IsCode(CardId.Daneen, CardId.Misc, CardId.Raptor, CardId.Squad, CardId.Chairman, CardId.Partner)));
            AddExecutor(ExecutorType.Summon, CardId.Squad);
            FinishRoutes();
        }

        private bool SelandeEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription != Util.GetStringId(CardId.Selande, 2)) return true;
            return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled()) && (Duel.Player == 0 || Respond());
        }

        private bool MiscEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand)
            {
                bool starter = Bot.GetMonsterCount() == 0 && !Hand(CardId.Selande) && Searchable(CardId.Selande) && Bot.HasInDeck(CardId.Squad);
                return Respond() || (Duel.Player == 0 && !Field(CardId.Daneen) && Live(CardId.Daneen)
                    && (starter || Field(CardId.Raptor) || Field(CardId.Squad) || Hand(CardId.Squad)));
            }
            // Keep Evolved available to revive when VELOX excavates on the next turn.
            if (Field(CardId.Daneen) || Field(CardId.Masquerena) || (Field(CardId.Wolf) && Field(CardId.Allos)) || !Bot.HasInDeck(CardId.Daneen))
                return false;
            AI.SelectNumber(1);
            return true;
        }

        private bool CanExcavate()
        {
            // The core reveals the materials. Leave a buffer against a long excavation.
            return Bot.LifePoints > 3200 && (Bot.HasInDeck(CardId.Daneen) || Bot.HasInDeck(CardId.Raptor) || Bot.HasInDeck(CardId.Misc))
                && (Bot.HasInDeck(CardId.Selande) || Bot.HasInDeck(CardId.Squad) || Bot.HasInDeck(CardId.Partner) || Bot.HasInDeck(CardId.Chairman));
        }

        private bool LinkPair(int first, int second)
        {
            ClientCard a = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(first));
            ClientCard b = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(second) && c != a);
            if (a == null || b == null) return false;
            AI.SelectMaterials(new List<ClientCard> { a, b });
            return true;
        }

        private bool CanExtendDolkka()
        {
            return Hand(CardId.Raptor) && !Field(CardId.Dolkka) && Bot.HasInExtra(CardId.Dolkka) &&
                Bot.GetFaceupMonsters().Any(c => c.Level == 4 && c.HasRace(CardRace.Dinosaur));
        }

        private bool MakeDolkka()
        {
            List<ClientCard> dinosaurs = Bot.GetFaceupMonsters().Where(c => c.Level == 4 && c.HasRace(CardRace.Dinosaur))
                .OrderBy(c => c.Attack).Take(2).ToList();
            if (dinosaurs.Count != 2 || Field(CardId.Dolkka)) return false;
            AI.SelectMaterials(dinosaurs);
            return true;
        }

        private bool SquadEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.MonsterZone)
                pendingTarget = TargetPrompt.Squad;
            return true;
        }

        private bool AllosEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.Allos, 2) ||
                (AI.SelectingEffectYn && ActivateDescription != Util.GetStringId(CardId.Allos, 1)))
                return true;
            if (!Util.IsTurn1OrMain2() && !Grave(CardId.Evolved)) return false;
            pendingTarget = TargetPrompt.Allos;
            return true;
        }

        private IList<ClientCard> ReviveWithAllos(IList<ClientCard> cards, int min, int max)
        {
            if (Field(CardId.Wolf) && Bot.HasInExtra(CardId.Dolkka) && !Field(CardId.Dolkka) &&
                Bot.GetFaceupMonsters().Any(c => c.Level == 4 && c.HasRace(CardRace.Dinosaur)) &&
                cards.Any(c => c.IsCode(CardId.Misc) && c.Location == CardLocation.Removed))
                return Prefer(cards, min, max, CardId.Misc);
            return Prefer(cards, min, max, CardId.Evolved, CardId.Selande, CardId.Daneen, CardId.Raptor, CardId.Misc);
        }

        private bool VeloxTarget(ClientCard c)
        {
            if (!CanTarget(c) || Util.IsChainTarget(c)) return false;
            // Destroying a resolving one-shot Spell does not stop its effect.
            return c.Location != CardLocation.SpellZone || c.IsFacedown() || !Duel.CurrentChain.Contains(c) ||
                c.HasType(CardType.Continuous) || c.HasType(CardType.Field) || c.HasType(CardType.Equip) ||
                c.HasType(CardType.Pendulum) || Util.IsChainTarget(Card);
        }

        private bool VeloxEffect()
        {
            if (!Ready() || Bot.LifePoints <= 2000 ||
                !Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(VeloxTarget))
                return false;
            pendingTarget = TargetPrompt.Destroy;
            return true;
        }

        private bool PrincessEffect()
        {
            if (!Ready()) return false;
            if (Card.Location != CardLocation.Grave) return Grave(CardId.Selande);
            // Once Princess returns, only FIRE monsters can be Special Summoned.
            if (Bot.HasInMonstersZone(CardId.Masquerena, notDisabled: true, faceUp: true) && Bot.HasInExtra(CardId.LittleKnight) ||
                Bot.HasInSpellZone(CardId.Report) && Bot.HasInExtra(CardId.Velox) &&
                Bot.GetFaceupMonsters().Concat(Bot.Hand).Any(c => c.HasRace(CardRace.Dinosaur)))
                return false;
            return Enemy.GetMonsterCount() > 0 && Bot.GetFaceupMonsters().Any(c => c.HasAttribute(CardAttribute.Fire));
        }

        private bool MakeMasquerena()
        {
            if (Field(CardId.Masquerena) || !Bot.HasInExtra(CardId.LittleKnight) || Field(CardId.Princess))
                return false;
            if (!Field(CardId.Wolf))
            {
                // A stopped starter or a crowded Raptor line can leave three
                // spare bodies but no Wolf. Preserve a partner for S:P.
                return Util.IsTurn1OrMain2() && Field(CardId.Partner) && !Field(CardId.Sheep) &&
                    Bot.GetFaceupMonsters().Count(c => c.HasType(CardType.Effect)) >= 3 &&
                    (LinkPair(CardId.Partner, CardId.Daneen) || LinkPair(CardId.Partner, CardId.Selande));
            }
            if (!Field(CardId.Evolved)) return false;
            // Keep ALLOS and the set Report live. If the excavation found
            // another Dinosaur, use that body in place of Miscellaneousaurus.
            if (Field(CardId.Allos))
            {
                foreach (int id in new[] { CardId.Misc, CardId.Raptor, CardId.Daneen, CardId.Squad, CardId.Selande, CardId.Chairman, CardId.Partner })
                    if (LinkPair(CardId.Evolved, id)) return true;
            }
            return Field(CardId.Dolkka) && LinkPair(CardId.Evolved, CardId.Allos);
        }

        private bool MasquerenaEffect()
        {
            if (!Ready() || Duel.Player != 1 || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) ||
                !Bot.HasInExtra(CardId.LittleKnight) || Duel.LastChainPlayer == 0 || Field(CardId.Princess))
                return false;
            if (!Bot.GetFaceupMonsters().Any(c => c != Card && c.HasType(CardType.Effect)))
                return false;
            return DefaultOnBecomeTarget() || Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(CanTarget);
        }

        private static bool CanTarget(ClientCard card)
        {
            return card.Controller == 1 && (card.IsFacedown() ||
                (!card.IsShouldNotBeTarget() && !card.IsShouldNotBeMonsterTarget()));
        }

        private bool LittleKnightEffect()
        {
            if (!Ready()) return false;
            if (ActivateDescription == Util.GetStringId(CardId.LittleKnight, 1) ||
                (ActivateDescription == -1 && Respond()))
            {
                if (!Respond() || !Enemy.GetFaceupMonsters().Any(CanTarget)) return false;
                pendingTarget = TargetPrompt.Protect;
                return true;
            }
            if (!Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(CanTarget) && Enemy.Graveyard.Count == 0)
                return false;
            if (Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && Enemy.GetMonsterCount() == 0)
                return false;
            pendingTarget = TargetPrompt.Banish;
            return true;
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 0 && location == CardLocation.MonsterZone)
            {
                // Cross-Sheep needs a Fusion in a diagonal zone. Leave the
                // straight path below the Extra Monster Zone for Wolf later.
                var link = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Sheep, CardId.Wolf));
                if (link != null)
                {
                    int linked = available & link.GetLinkedZones() & Zones.MainMonsterZones;
                    if (linked != 0 && (link.IsCode(CardId.Wolf) || cardId == CardId.Allos || cardId == CardId.Velox))
                        return linked;
                    int outer = available & (Zones.z0 | Zones.z2 | Zones.z4);
                    if (outer != 0 && link.IsCode(CardId.Sheep)) return outer;
                }
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }

        public override void OnNewPhase()
        {
            pendingMasquerena = null;
            pendingTarget = TargetPrompt.None;
            base.OnNewPhase();
        }

        public override void OnChainEnd()
        {
            pendingTarget = TargetPrompt.None;
            base.OnChainEnd();
        }

        public override void OnSpSummoning()
        {
            pendingMasquerena = null;
            base.OnSpSummoning();
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            // At chain link one the material prompts may arrive after chain end.
            if (pendingMasquerena != null)
            {
                if (hint == HintMsg.LinkMaterial && Duel.Player == 1 && min <= 2 && max >= 1 &&
                    Bot.GetFaceupMonsters().Contains(pendingMasquerena))
                {
                    var materials = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone &&
                        c.IsFaceup() && c.HasType(CardType.Effect)).Distinct()
                        .OrderByDescending(c => c == pendingMasquerena)
                        .ThenByDescending(c => Util.IsChainTarget(c))
                        .ThenByDescending(c => c.IsCode(CardId.Evolved, CardId.Squad, CardId.Selande, CardId.Daneen, CardId.Misc, CardId.Raptor, CardId.Chairman, CardId.Partner))
                        .ThenByDescending(c => c.IsCode(CardId.Wolf))
                        .ThenBy(c => c.IsCode(CardId.Dolkka) && c.HasXyzMaterial())
                        .ThenBy(c => c.Attack).Take(System.Math.Max(1, min)).ToList();
                    if (materials.Count >= min && materials.Count > 0) return materials;
                }
                pendingMasquerena = null;
            }

            // These are activation targets. The chain may still show the previous link.
            if (pendingTarget != TargetPrompt.None && Duel.SolvingChainIndex == 0 && min <= 1 && max == 1)
            {
                var stage = pendingTarget;
                pendingTarget = TargetPrompt.None;
                if (stage == TargetPrompt.Squad && hint == HintMsg.Target)
                    return Prefer(cards, min, max, CardId.Squad);
                if (stage == TargetPrompt.Allos && hint == HintMsg.SpSummon)
                    return ReviveWithAllos(cards, min, max);
                if (stage == TargetPrompt.Destroy && hint == HintMsg.Destroy)
                {
                    var free = cards.Where(c => c.Controller == 1 && !Util.IsChainTarget(c)).ToList();
                    return Threat(free, min, max) ?? Threat(cards, min, max);
                }
                if (hint == HintMsg.Remove)
                {
                    if (stage == TargetPrompt.Protect)
                    {
                        ClientCard ally = cards.Where(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone &&
                            c.IsFaceup()).OrderByDescending(c => Util.IsChainTarget(c))
                            .ThenByDescending(c => c.IsCode(CardId.LittleKnight)).FirstOrDefault();
                        if (ally != null)
                        {
                            pendingTarget = TargetPrompt.Opponent;
                            return new[] { ally };
                        }
                    }
                    if (stage == TargetPrompt.Banish || stage == TargetPrompt.Opponent)
                    {
                        ClientCard target = cards.Where(c => c.Controller == 1 &&
                            (c.IsOnField() || (stage == TargetPrompt.Banish && c.Location == CardLocation.Grave)))
                            .OrderByDescending(c => c.IsOnField()).ThenByDescending(c => c.IsFaceup() && c.IsFloodgate())
                            .ThenByDescending(c => c.IsFaceup() && c.Location == CardLocation.MonsterZone)
                            .ThenByDescending(c => c.IsFaceup() ? c.Attack : 0).FirstOrDefault();
                        if (target != null) return new[] { target };
                    }
                }
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (source == CardId.Masquerena && hint == HintMsg.SpSummon)
            {
                var summon = Prefer(cards, min, max, CardId.LittleKnight);
                if (summon != null) pendingMasquerena = RouteLink().RelatedCard;
                return summon;
            }
            if (source == CardId.Selande)
            {
                if (hint == HintMsg.Disable) return Threat(cards, min, max);
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, Field(CardId.Daneen) ? CardId.Squad : CardId.Daneen, CardId.Chairman, CardId.Squad);
                return Prefer(cards, min, max, CardId.Report, CardId.Applied);
            }
            if (source == CardId.Daneen && hint == HintMsg.AddToHand)
            {
                if (Field(CardId.Daneen) && Bot.GetMonsterCount() == 1 && !Hand(CardId.Selande) &&
                    Bot.Banished.Any(c => c.IsCode(CardId.Misc)))
                    return Prefer(cards, min, max, CardId.Selande, CardId.Squad, CardId.Partner);
                return Prefer(cards, min, max, Hand(CardId.Squad) || Field(CardId.Squad) ? CardId.Partner : CardId.Squad, CardId.Chairman);
            }
            if (source == CardId.Evolved)
                return Prefer(cards, min, max, Hand(CardId.Applied) ? CardId.Report : CardId.Applied, CardId.Report, CardId.Partner);
            if (source == CardId.Squad) return Prefer(cards, min, max, CardId.Squad);
            if (source == CardId.Applied || source == CardId.Report || source == CardId.Daneen)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, source == CardId.Daneen ? CardId.Evolved : source == CardId.Report || Field(CardId.Allos)
                        ? CardId.Velox : CardId.Allos, CardId.Allos, CardId.Velox, CardId.Comprex);
                if (source == CardId.Applied && hint == HintMsg.FusionMaterial)
                    return Prefer(cards, min, max, CardId.Misc, CardId.Selande, CardId.Raptor, CardId.Daneen, CardId.Squad, CardId.Chairman, CardId.Partner);
                if (source == CardId.Report && hint == HintMsg.FusionMaterial)
                    return Prefer(cards, min, max, CardId.Squad, CardId.Chairman, CardId.Partner, CardId.Daneen, CardId.Evolved, CardId.Raptor, CardId.Misc, CardId.Allos, CardId.Selande);
                return Prefer(cards, min, max, CardId.Daneen, CardId.Squad, CardId.Misc, CardId.Raptor, CardId.Chairman, CardId.Partner, CardId.Selande);
            }
            if (hint == HintMsg.Destroy || hint == HintMsg.Disable)
                return Threat(cards, min, max) ?? Prefer(cards, min, max, CardId.Wolf, CardId.Selande, CardId.Evolved);
            if (source == CardId.Dig) return Prefer(cards, min, max, CardId.Raptor, CardId.Misc, CardId.Daneen);
            if (source == CardId.Raptor) return Prefer(cards, min, max, CardId.Misc, CardId.Daneen);
            if (source == CardId.Misc) return Prefer(cards, min, max, hint == HintMsg.Remove ? CardId.Misc : CardId.Daneen);
            if (source == CardId.Sheep && hint == HintMsg.SpSummon)
                return Prefer(cards, min, max, CardId.Misc, CardId.Raptor, CardId.Daneen, CardId.Squad, CardId.Selande);
            // After a stopped Selande, Partner can bring out Oviraptor
            // instead of a duplicate Selande and restart through Misc.
            if (source == CardId.Partner && Field(CardId.Partner) &&
                (CanExtendDolkka() || Field(CardId.Selande) && !Field(CardId.Evolved) && !Field(CardId.Allos) &&
                    !Field(CardId.Daneen) && Searchable(CardId.Misc) && Bot.HasInDeck(CardId.Daneen)) &&
                cards.Any(c => c.Controller == 0 && c.IsCode(CardId.Raptor)))
                return Prefer(cards, min, max, CardId.Raptor);
            if (source == CardId.Partner || source == CardId.Princess || source == CardId.Wolf)
                return Prefer(cards, min, max, Hand(CardId.Partner) && source == CardId.Partner ? CardId.Partner : CardId.Selande, CardId.Daneen, CardId.Misc, CardId.Chairman);
            if (source == CardId.Allos && hint == HintMsg.SpSummon) return ReviveWithAllos(cards, min, max);
            return null;
        }
    }
}
