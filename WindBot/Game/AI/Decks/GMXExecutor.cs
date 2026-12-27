using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("GMX", "AI_GMX")]
    public class GMXExecutor : RouteExecutor
    {
        private const int Selande = 20049870;
        private const int Daneen = 29927283;
        private const int Squad = 39706423;
        private const int Partner = 2618725;
        private const int Chairman = 56034579;
        private const int Applied = 18795635;
        private const int Report = 38984832;
        private const int Misc = 38572779;
        private const int Raptor = 44335251;
        private const int Dig = 47325505;
        private const int Evolved = 1595137;
        private const int Allos = 56311997;
        private const int Velox = 82706696;
        private const int Comprex = 75191028;
        private const int Sheep = 50277355;
        private const int Princess = 2772337;
        private const int Wolf = 87871125;
        private const int Dolkka = 42752141;
        private const int Masquerena = 65741786;
        private const int LittleKnight = 29301450;

        private enum TargetPrompt { None, Squad, Allos, Destroy, Banish, Protect, Opponent }
        private TargetPrompt pendingTarget;
        private ClientCard pendingMasquerena;

        public GMXExecutor(GameAI ai, Duel duel)
            : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Dolkka, () => Ready() && Respond());
            AddExecutor(ExecutorType.Activate, LittleKnight, LittleKnightEffect);
            AddExecutor(ExecutorType.Activate, Masquerena, MasquerenaEffect);
            AddExecutor(ExecutorType.Activate, Velox, VeloxEffect);
            AddExecutor(ExecutorType.Activate, Comprex, () => Enemy.GetMonsterCount() >= Bot.GetMonsterCount());
            AddExecutor(ExecutorType.Activate, Selande, SelandeEffect);
            AddExecutor(ExecutorType.Activate, Evolved, Ready);
            AddExecutor(ExecutorType.Activate, Sheep, Ready);
            AddExecutor(ExecutorType.Activate, Wolf, Ready);
            AddExecutor(ExecutorType.Activate, Princess, PrincessEffect);
            AddExecutor(ExecutorType.Summon, Selande);
            AddExecutor(ExecutorType.Activate, Squad, SquadEffect);
            AddExecutor(ExecutorType.Activate, Daneen, Ready);
            AddExecutor(ExecutorType.Activate, Dig, () => !Hand(Raptor) && !Field(Selande) && Searchable(Raptor));
            AddExecutor(ExecutorType.Summon, Raptor);
            AddExecutor(ExecutorType.Activate, Raptor, () => Ready() && (AI.SelectingEffectYn
                || ActivateDescription == Util.GetStringId(Raptor, 0)));
            AddExecutor(ExecutorType.Activate, Chairman, () => Card.Location == CardLocation.Hand
                ? !Hand(Applied) && CanExcavate() && DefaultCheckWhetherBotCanSearch() : Ready());
            AddExecutor(ExecutorType.SpSummon, Sheep, () => Hand(Applied) && CanExcavate()
                && !Field(Sheep) && LinkPair(Selande, Evolved));
            AddExecutor(ExecutorType.Activate, Applied, CanExcavate);
            AddExecutor(ExecutorType.SpSummon, Princess, () => Grave(Selande) && LinkPair(Sheep, Evolved));
            AddExecutor(ExecutorType.SpSummon, Wolf, () => LinkPair(Princess, Selande));
            AddExecutor(ExecutorType.Activate, Misc, MiscEffect);
            AddExecutor(ExecutorType.Activate, Partner, () => Card.Location != CardLocation.Hand
                || Hand(Daneen) || Grave(Selande) || Grave(Chairman) || !Field(Allos));
            AddExecutor(ExecutorType.Activate, Allos, AllosEffect);
            AddExecutor(ExecutorType.SpSummon, Dolkka, MakeDolkka);
            AddExecutor(ExecutorType.SpSummon, Masquerena, MakeMasquerena);
            AddExecutor(ExecutorType.Activate, Report, () => Card.Location == CardLocation.Grave
                ? DefaultCheckWhetherBotCanSearch() : Enemy.GetMonsterCount() > 0
                    && (Duel.Player == 0 || !Field(Velox) || DefaultOnBecomeTarget()));
            AddExecutor(ExecutorType.Summon, Squad);
            FinishRoutes();
        }

        private bool SelandeEffect()
        {
            if (!Ready()) return false;
            if (AI.SelectingEffectYn || ActivateDescription != Util.GetStringId(Selande, 2)) return true;
            return Enemy.GetFaceupMonsters().Any(c => !c.IsDisabled()) && (Duel.Player == 0 || Respond());
        }

        private bool MiscEffect()
        {
            if (!Ready()) return false;
            if (Card.Location == CardLocation.Hand)
            {
                bool starter = Bot.GetMonsterCount() == 0 && !Hand(Selande) && Searchable(Selande) && Bot.HasInDeck(Squad);
                return Respond() || (Duel.Player == 0 && !Field(Daneen) && Live(Daneen)
                    && (starter || Field(Raptor) || Field(Squad) || Hand(Squad)));
            }
            // Keep Evolved available to revive when VELOX excavates on the next turn.
            if (Field(Daneen) || Field(Masquerena) || (Field(Wolf) && Field(Allos)) || !Bot.HasInDeck(Daneen))
                return false;
            AI.SelectNumber(1);
            return true;
        }

        private bool CanExcavate()
        {
            // The core reveals the materials. Leave a buffer against a long excavation.
            return Bot.LifePoints > 3200 && (Bot.HasInDeck(Daneen) || Bot.HasInDeck(Raptor) || Bot.HasInDeck(Misc))
                && (Bot.HasInDeck(Selande) || Bot.HasInDeck(Squad) || Bot.HasInDeck(Partner) || Bot.HasInDeck(Chairman));
        }

        private bool LinkPair(int first, int second)
        {
            ClientCard a = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(first));
            ClientCard b = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(second) && c != a);
            if (a == null || b == null) return false;
            AI.SelectMaterials(new List<ClientCard> { a, b });
            return true;
        }

        private bool MakeDolkka()
        {
            List<ClientCard> dinosaurs = Bot.GetFaceupMonsters().Where(c => c.Level == 4 && c.HasRace(CardRace.Dinosaur))
                .OrderBy(c => c.Attack).Take(2).ToList();
            if (dinosaurs.Count != 2 || Field(Dolkka)) return false;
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
            if (ActivateDescription == Util.GetStringId(Allos, 2) ||
                (AI.SelectingEffectYn && ActivateDescription != Util.GetStringId(Allos, 1)))
                return true;
            if (!Util.IsTurn1OrMain2() && !Grave(Evolved)) return false;
            pendingTarget = TargetPrompt.Allos;
            return true;
        }

        private IList<ClientCard> ReviveWithAllos(IList<ClientCard> cards, int min, int max)
        {
            if (Field(Wolf) && Bot.HasInExtra(Dolkka) && !Field(Dolkka) &&
                Bot.GetFaceupMonsters().Any(c => c.Level == 4 && c.HasRace(CardRace.Dinosaur)) &&
                cards.Any(c => c.IsCode(Misc) && c.Location == CardLocation.Removed))
                return Prefer(cards, min, max, Misc);
            return Prefer(cards, min, max, Evolved, Selande, Daneen, Raptor, Misc);
        }

        private bool VeloxEffect()
        {
            if (!Ready() || Bot.LifePoints <= 2000 ||
                !Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c => CanTarget(c) && !Util.IsChainTarget(c)))
                return false;
            pendingTarget = TargetPrompt.Destroy;
            return true;
        }

        private bool PrincessEffect()
        {
            if (!Ready()) return false;
            if (Card.Location != CardLocation.Grave) return Grave(Selande);
            // Once Princess returns, only FIRE monsters can be Special Summoned.
            if (Bot.HasInMonstersZone(Masquerena, notDisabled: true, faceUp: true) && Bot.HasInExtra(LittleKnight) ||
                Bot.HasInSpellZone(Report) && Bot.HasInExtra(Velox) &&
                Bot.GetFaceupMonsters().Concat(Bot.Hand).Any(c => c.HasRace(CardRace.Dinosaur)))
                return false;
            return Enemy.GetMonsterCount() > 0 && Bot.GetFaceupMonsters().Any(c => c.HasAttribute(CardAttribute.Fire));
        }

        private bool MakeMasquerena()
        {
            if (!Field(Wolf) || !Bot.HasInExtra(LittleKnight) || !Field(Evolved) || Field(Princess))
                return false;
            // Keep ALLOS and the set Report live. If the excavation found
            // another Dinosaur, use that body in place of Miscellaneousaurus.
            if (Field(Allos))
            {
                foreach (int id in new[] { Misc, Raptor, Daneen, Squad, Selande, Chairman, Partner })
                    if (LinkPair(Evolved, id)) return true;
            }
            return Field(Dolkka) && LinkPair(Evolved, Allos);
        }

        private bool MasquerenaEffect()
        {
            if (!Ready() || Duel.Player != 1 || (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) ||
                !Bot.HasInExtra(LittleKnight) || Duel.LastChainPlayer == 0 || Field(Princess))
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
            if (ActivateDescription == Util.GetStringId(LittleKnight, 1) ||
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
                var link = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(Sheep, Wolf));
                if (link != null)
                {
                    int linked = available & link.GetLinkedZones() & Zones.MainMonsterZones;
                    if (linked != 0 && (link.IsCode(Wolf) || cardId == Allos || cardId == Velox))
                        return linked;
                    int outer = available & (Zones.z0 | Zones.z2 | Zones.z4);
                    if (outer != 0 && link.IsCode(Sheep)) return outer;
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
                        .ThenByDescending(c => c.IsCode(Evolved, Squad, Selande, Daneen, Misc, Raptor, Chairman, Partner))
                        .ThenByDescending(c => c.IsCode(Wolf))
                        .ThenBy(c => c.IsCode(Dolkka) && c.HasXyzMaterial())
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
                    return Prefer(cards, min, max, Squad);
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
                            .ThenByDescending(c => c.IsCode(LittleKnight)).FirstOrDefault();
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
            if (source == Masquerena && hint == HintMsg.SpSummon)
            {
                var summon = Prefer(cards, min, max, LittleKnight);
                if (summon != null) pendingMasquerena = RouteLink().RelatedCard;
                return summon;
            }
            if (source == Selande)
            {
                if (hint == HintMsg.Disable) return Threat(cards, min, max);
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, Field(Daneen) ? Squad : Daneen, Chairman, Squad);
                return Prefer(cards, min, max, Report, Applied);
            }
            if (source == Daneen && hint == HintMsg.AddToHand)
            {
                if (Field(Daneen) && Bot.GetMonsterCount() == 1 && !Hand(Selande) &&
                    Bot.Banished.Any(c => c.IsCode(Misc)))
                    return Prefer(cards, min, max, Selande, Squad, Partner);
                return Prefer(cards, min, max, Hand(Squad) || Field(Squad) ? Partner : Squad, Chairman);
            }
            if (source == Evolved)
                return Prefer(cards, min, max, Hand(Applied) ? Report : Applied, Report, Partner);
            if (source == Squad) return Prefer(cards, min, max, Squad);
            if (source == Applied || source == Report || source == Daneen)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, source == Daneen ? Evolved : source == Report || Field(Allos)
                        ? Velox : Allos, Allos, Velox, Comprex);
                if (source == Applied && hint == HintMsg.FusionMaterial)
                    return Prefer(cards, min, max, Misc, Selande, Raptor, Daneen, Squad, Chairman, Partner);
                if (source == Report && hint == HintMsg.FusionMaterial)
                    return Prefer(cards, min, max, Squad, Chairman, Partner, Daneen, Evolved, Raptor, Misc, Allos, Selande);
                return Prefer(cards, min, max, Daneen, Squad, Misc, Raptor, Chairman, Partner, Selande);
            }
            if (hint == HintMsg.Destroy || hint == HintMsg.Disable)
                return Threat(cards, min, max) ?? Prefer(cards, min, max, Wolf, Selande, Evolved);
            if (source == Dig) return Prefer(cards, min, max, Raptor, Misc, Daneen);
            if (source == Raptor) return Prefer(cards, min, max, Misc, Daneen);
            if (source == Misc) return Prefer(cards, min, max, hint == HintMsg.Remove ? Misc : Daneen);
            if (source == Sheep && hint == HintMsg.SpSummon)
                return Prefer(cards, min, max, Misc, Raptor, Daneen, Squad, Selande);
            if (source == Partner || source == Princess || source == Wolf)
                return Prefer(cards, min, max, Hand(Partner) && source == Partner ? Partner : Selande, Daneen, Misc, Chairman);
            if (source == Allos && hint == HintMsg.SpSummon) return ReviveWithAllos(cards, min, max);
            return null;
        }
    }
}
