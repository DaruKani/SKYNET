using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // The host offers Synchros both as monsters
    // and as Continuous Spells. A placement must never count as a material.
    [Deck("Angelechy", "AI_Angelechy")]
    public sealed class AngelechyExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int GhostOgreSnowRabbit = 59438930; // Ghost Ogre & Snow Rabbit
            public const int EffectVeiler = 97268402; // Effect Veiler
            public const int DrollLockBird = 94145021; // Droll & Lock Bird
            public const int MulcharmyFuwalos = 42141493; // Mulcharmy Fuwalos

            // Spell Cards
            public const int Problem = 17782288; // Angelechy Problem
            public const int Opposition = 86457955; // Angelechy Opposition
            public const int Score = 13068112; // Angelechy Strategy Score
            public const int Goods = 35726888; // Foolish Burial Goods
            public const int Terraforming = 73628505; // Terraforming
            public const int Brilliant = 59062857; // Angelechy Brilliant Move
            public const int Endgame = 12845564; // Angelechy Endgame Problem

            // Trap Cards
            public const int E4 = 80565021; // Angelechy Opening to e4
            public const int Disturbance = 54171327; // Angelechy Disturbance
            public const int Verdict = 48340269; // Angelechy Verdict
            public const int Purge = 97045737; // Dominus Purge (Overframe 97045738)
            public const int Impulse = 40366667; // Dominus Impulse (Overframe 40366668)

            // Extra Deck
            public const int Hyperion = 63101468; // Masterflare Hyperion
            public const int AssaultDragon = 73218989; // Black-Winged Assault Dragon
            public const int Castellan = 50284408; // Angelechy Castellan
            public const int Bastion = 28904860; // Angelechy Bastion
            public const int Shatranga = 42410161; // Angelechy Shatranga
            public const int Destrier = 55393975; // Angelechy Destrier
            public const int Enlisted = 81797573; // Angelechy Enlisted
            public const int Seneschal = 86673403; // Angelechy Seneschal
            public const int ChaosAngel = 22850702; // Chaos Angel (Overframe 22850703)
            public const int Kusanagi = 31114334; // Assault Blackwing - Kusanagi the Gathering Storm
            public const int Legatia = 15982593; // Centur-Ion Legatia
        }

        private readonly HashSet<int> _started = new HashSet<int>();

        public AngelechyExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, _CardId.MulcharmyFuwalos, () => Duel.Player == 1 && Ready());
            AddExecutor(ExecutorType.Activate, _CardId.GhostOgreAndSnowRabbit, DefaultGhostOgreAndSnowRabbit);
            AddExecutor(ExecutorType.Activate, _CardId.LockBird, () => Duel.Player == 1 && Ready());
            AddExecutor(ExecutorType.Activate, CardId.Purge, () => Respond() && Ready());
            // Impulse from hand locks out our LIGHT monster effects for the duel.
            AddExecutor(ExecutorType.Activate, CardId.Hyperion, () => Ready() && Respond()
                && Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(HyperionTarget));
            AddExecutor(ExecutorType.Activate, CardId.Impulse, () => Respond() && Ready()
                && (Card.Location == CardLocation.SpellZone || Placed(CardId.Castellan) && Pieces() >= 3 && !Body(CardId.Hyperion)));
            AddExecutor(ExecutorType.Activate, CardId.E4, () => Ready() && (Duel.Player == 1 || Card.Location != CardLocation.Hand));
            AddExecutor(ExecutorType.Activate, CardId.Verdict, UseVerdict);
            AddExecutor(ExecutorType.Activate, CardId.Disturbance, Disturb);
            AddExecutor(ExecutorType.Activate, CardId.Endgame, UseEndgame);

            AddExecutor(ExecutorType.Activate, CardId.Destrier, PieceEffect);
            AddExecutor(ExecutorType.Activate, CardId.Castellan, PieceEffect);
            AddExecutor(ExecutorType.Activate, CardId.Bastion, PieceEffect);
            AddExecutor(ExecutorType.Activate, CardId.Shatranga, PieceEffect);
            AddExecutor(ExecutorType.Activate, CardId.ChaosAngel, () => Ready() && EnemyBoard());
            AddExecutor(ExecutorType.Activate, CardId.Legatia, () => Ready() && Bot.Deck.Count > 0 && DefaultCheckWhetherBotCanDraw());
            AddExecutor(ExecutorType.Activate, CardId.AssaultDragon, () => Enemy.GetMonsterCount() > Bot.GetMonsterCount() + 1
                && Pieces() < 2);

            AddExecutor(ExecutorType.Activate, CardId.Goods, () => Ready() && CanSendSpell()
                && (Searchable(CardId.Disturbance) || (!Grave(CardId.Verdict) && Bot.HasInDeck(CardId.Verdict) && Field(CardId.Problem))));
            AddExecutor(ExecutorType.Activate, CardId.Problem, UseProblem);
            AddExecutor(ExecutorType.Activate, CardId.Score, () => Card.Location != CardLocation.Grave
                && Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Opposition, () => Card.Location != CardLocation.Grave
                && Ready() && Bot.HasInExtra(CardId.Seneschal));

            AddExecutor(ExecutorType.SpSummon, CardId.Kusanagi, () => Duel.Turn > 1 && Enemy.GetMonsterCount() > 0 && MakeWith(CardId.Destrier));
            AddExecutor(ExecutorType.SpSummon, CardId.ChaosAngel, () => HasThreat() && MakeWith(CardId.Bastion));
            AddExecutor(ExecutorType.SpSummon, CardId.Hyperion, () => MakeWith(CardId.Bastion));
            AddExecutor(ExecutorType.SpSummon, CardId.Legatia, () => MakeWith(CardId.Shatranga));
            AddExecutor(ExecutorType.SpSummon, CardId.AssaultDragon, () => MakeWith(CardId.Bastion));
            AddExecutor(ExecutorType.Activate, CardId.Enlisted, () => Ready() && Enemy.GetMonsters().Any(c =>
                (!c.IsFaceup() || !c.IsCode(CardId.Seneschal)) && Math.Abs(Column(c) - Column(Card)) == 1));
            AddExecutor(ExecutorType.Activate, CardId.Score, () => Card.Location == CardLocation.Grave && Ready() && BreakBoard());
            AddExecutor(ExecutorType.Activate, CardId.Brilliant, () => Ready() && BreakBoard()
                && (Card.Location != CardLocation.Grave || Hand(CardId.Disturbance) || Field(CardId.Problem)));
            AddExecutor(ExecutorType.Activate, CardId.Opposition, () => Card.Location == CardLocation.Grave
                && Ready() && OppositionReturns(Bot.Graveyard.Concat(Bot.Banished)).Count > 0);

            // Four Continuous Spells leave one trap slot. The solo Opposition
            // line needs a second free slot to resolve e4 during the Draw Phase.
            AddExecutor(ExecutorType.SpellSet, CardId.Verdict, () => Pieces() > 0 && !Bot.HasInSpellZone(CardId.Verdict)
                && Bot.GetSpellCountWithoutField() < 5);
            AddExecutor(ExecutorType.SpellSet, CardId.E4, () => Bot.GetSpellCountWithoutField() <= 3 && DefaultSpellSet());
            AddExecutor(ExecutorType.SpellSet, CardId.Impulse, SpareSlot);
            AddExecutor(ExecutorType.SpellSet, CardId.Purge, SpareSlot);
            AddExecutor(ExecutorType.SpellSet, CardId.Disturbance, SpareSlot);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player == 0 && card != null && card.IsCode(CardId.Score, CardId.Opposition)
                && card.Location != CardLocation.Grave && card.Location != CardLocation.Removed)
                _started.Add(card.Id);
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _started.Clear();
        }

        private bool SpareSlot()
        {
            return !Bot.HasInSpellZone(CardId.E4) && Bot.GetSpellCountWithoutField() < 4 && DefaultSpellSet();
        }

        private bool CanSendSpell()
        {
            return !DefaultCheckWhetherBotWillBeBanished(CardType.Spell | CardType.Trap, CardLocation.Deck);
        }

        private static bool Piece(ClientCard c)
        {
            return c.IsFaceup() && c.IsCode(CardId.Enlisted, CardId.Seneschal, CardId.Bastion, CardId.Shatranga, CardId.Destrier, CardId.Castellan);
        }

        private int Pieces()
        {
            return Bot.GetSpells().Count(Piece);
        }

        private bool Placed(int id)
        {
            return Bot.HasInSpellZone(id, faceUp: true);
        }

        private bool Body(int id)
        {
            return Bot.HasInMonstersZone(id, faceUp: true);
        }

        private bool HasThreat()
        {
            return Enemy.GetMonsters().Any(c => !c.IsFaceup() || !c.IsCode(CardId.Seneschal)) || Enemy.GetSpellCount() > 0;
        }

        private bool HyperionTarget(ClientCard card)
        {
            if (card.Controller != 1 || (card.IsFaceup() && card.IsCode(CardId.Seneschal))) return false;
            // Banishing a resolving Normal Spell or Trap does not negate it.
            return card.Location != CardLocation.SpellZone || !Duel.CurrentChain.Contains(card)
                || card.HasType(CardType.Field | CardType.Continuous | CardType.Equip | CardType.Pendulum);
        }

        private bool MakeWith(int partner)
        {
            List<ClientCard> bodies = Bot.GetFaceupMonsters();
            ClientCard tuner = bodies.FirstOrDefault(c => c.IsCode(CardId.Enlisted) && c.HasType(CardType.Tuner));
            ClientCard other = bodies.FirstOrDefault(c => c.IsCode(partner));
            if (tuner == null || other == null || tuner.Level + other.Level != Card.Data.Level)
                return false;
            AI.SelectMaterials(new[] { tuner, other }, HintMsg.SynchroMaterial);
            return true;
        }

        // Re-evaluate the remaining half of the two-starter route after each
        // actual search. An attempted Score cannot search again after Ash.
        private int MissingStarter()
        {
            if (!Hand(CardId.Opposition) && !_started.Contains(CardId.Opposition) && Bot.HasInExtra(CardId.Seneschal))
                return CardId.Opposition;
            if (!Field(CardId.Problem) && !Hand(CardId.Problem) && !Body(CardId.Enlisted) && !Placed(CardId.Castellan)
                && Bot.Hand.Any(c => c.IsSpell() || c.IsTrap()))
                return CardId.Problem;
            if (!Hand(CardId.Endgame) && !Field(CardId.Endgame) && (Pieces() >= 2 || Field(CardId.Problem)))
                return CardId.Endgame;
            return !Hand(CardId.Verdict) && !Bot.HasInSpellZone(CardId.Verdict) ? CardId.Verdict : CardId.E4;
        }

        private int Placement(int source)
        {
            if (source == CardId.E4)
                return !Placed(CardId.Castellan) ? CardId.Castellan : CardId.Destrier;
            if (source == CardId.Verdict)
                return !Placed(CardId.Bastion) ? CardId.Bastion : CardId.Destrier;
            if (source == CardId.Opposition && !Body(CardId.Enlisted) && !Placed(CardId.Destrier)
                && !Bot.Hand.Any(c => c.IsSpell() || c.IsTrap()) && !Field(CardId.Problem))
                return CardId.Bastion;
            if (!Placed(CardId.Destrier) && !Placed(CardId.Castellan) && DefaultCheckWhetherBotCanSearch())
                return CardId.Destrier;
            return !Placed(CardId.Castellan) ? CardId.Castellan : CardId.Bastion;
        }

        private static bool Fairy(ClientCard card)
        {
            return card != null && (card.HasRace(CardRace.Fairy)
                || card.Race == 0 && card.Data != null && (card.Data.Race & (int)CardRace.Fairy) != 0);
        }

        private List<ClientCard> OppositionReturns(IEnumerable<ClientCard> candidates)
        {
            List<ClientCard> recover = candidates.Where(c => c != null && c.Controller == 0
                && !c.IsCode(CardId.Opposition) && c.HasSetcode(0x1e2)
                && ((c.Location == CardLocation.Grave && c.IsMonster())
                    || (c.Location == CardLocation.Removed && c.IsFaceup())))
                .Distinct().OrderByDescending(c => c.IsMonster()).ToList();

            // Seneschal sends its material back to the Extra Deck. Enlisted can be
            // the only Fairy left to pay Hyperion's banish on the opponent's turn.
            if (Body(CardId.Hyperion) && !Bot.Hand.Any(Fairy)
                && !Bot.Graveyard.Any(c => Fairy(c) && !recover.Contains(c)))
            {
                ClientCard reserve = recover.Where(c => c.Location == CardLocation.Grave && Fairy(c))
                    .OrderByDescending(c => c.IsCode(CardId.Enlisted)).FirstOrDefault();
                if (reserve != null) recover.Remove(reserve);
            }
            return recover;
        }

        private bool UseProblem()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Problem) && !Field(CardId.Endgame)
                    && Bot.Hand.Any(c => c != Card && (c.IsSpell() || c.IsTrap()));
            if (ActivateDescription == Util.GetStringId(CardId.Problem, 0))
                return Pieces() > 0;
            return Bot.HasInExtra(CardId.Enlisted) && !Body(CardId.Enlisted)
                && Bot.Hand.Any(c => c.IsSpell() || c.IsTrap());
        }

        private bool UseEndgame()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(CardId.Endgame) && !Field(CardId.Problem) && Pieces() > 0;
            return ActivateDescription == Util.GetStringId(CardId.Endgame, 4)
                || ActivateDescription == Util.GetStringId(CardId.Endgame, 5)
                || (Duel.Player == 1 && Duel.Phase == DuelPhase.Standby
                    && Bot.Deck.Count > 0 && DefaultCheckWhetherBotCanDraw());
        }

        private bool Disturb()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return DefaultCheckWhetherBotCanSearch() && Duel.CurrentChain.Count == 0
                    && (Duel.Player == 0 || !Hand(CardId.E4));
            return Respond() && Body(CardId.Enlisted) && Enemy.GetFaceupMonsters().Count > 0;
        }

        private bool UseVerdict()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
            {
                if (Duel.CurrentChain.Count > 0 || Bot.GetSpellCountWithoutField() >= 5
                    || !Bot.ExtraDeck.Any(c => c != null && c.HasSetcode(0x1e2) && !Placed(c.Id)))
                    return false;
                if (Placed(CardId.Bastion))
                    return Body(CardId.Destrier) && !Placed(CardId.Destrier) && Placed(CardId.Castellan);
                if (!Placed(CardId.Castellan) && Hand(CardId.Opposition) && !_started.Contains(CardId.Opposition))
                    return false;
                // Wait for the second half of Opposition + Problem before
                // sending Problem. On the first e4, free the EMZ instead.
                return (Field(CardId.Problem) && (Body(CardId.Enlisted) || Body(CardId.Destrier) || Placed(CardId.Castellan)))
                    || Hand(CardId.Disturbance) || (Placed(CardId.Castellan) && Hand(CardId.Brilliant));
            }
            if (!HasThreat())
                return false;
            int count = Pieces() + Bot.GetFaceupMonsters().Count(Piece)
                + Enemy.GetFaceupMonsters().Count(Piece) + Enemy.GetSpells().Count(Piece);
            if (count >= 5)
                return Enemy.GetMonsterCount() >= 2 || Respond() || Duel.Player == 0;
            ClientCard link = Duel.GetCurrentChainCard();
            return count > 0 && ((Respond() && link != null && link.IsFaceup()
                && (link.Location & CardLocation.Onfield) != 0) || (Duel.Player == 0 && Enemy.GetFaceupMonsters().Count > 0));
        }

        private bool BreakBoard()
        {
            return Duel.Player == 0 && HasThreat() && Pieces() > 0 && !Bot.HasInSpellZone(CardId.Verdict);
        }

        private static int Column(ClientCard card)
        {
            int seq = card.Sequence == 5 ? 1 : card.Sequence == 6 ? 3 : card.Sequence;
            return card.Controller == 0 ? seq : 4 - seq;
        }

        private bool PieceEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.SpellZone)
            {
                if (Card.IsCode(CardId.Shatranga) && (Grave(CardId.Verdict) || Grave(CardId.E4) || Grave(CardId.Disturbance)))
                    return true;
                if (Card.IsCode(CardId.Destrier, CardId.Shatranga))
                    return DefaultCheckWhetherBotCanSearch();
                return (Card.IsCode(CardId.Castellan) && CanSendSpell()) || (Card.IsCode(CardId.Bastion) && !Placed(CardId.Shatranga));
            }
            // The donated Seneschal counts toward Verdict even on the opposite field.
            bool keepSeneschal = (Hand(CardId.Verdict) || Bot.HasInSpellZone(CardId.Verdict))
                && Pieces() + Bot.GetFaceupMonsters().Count(Piece)
                    + Enemy.GetFaceupMonsters().Count(Piece) + Enemy.GetSpells().Count(Piece) == 5;
            IEnumerable<ClientCard> monsters = Enemy.GetMonsters().Where(c =>
                !keepSeneschal || !c.IsFaceup() || !c.IsCode(CardId.Seneschal));
            IEnumerable<ClientCard> spells = Enemy.GetSpells().Where(c => c.Sequence < 5);
            if (Card.IsCode(CardId.Bastion))
                return monsters.Concat(spells).Any(c => Column(c) == Column(Card));
            if (Card.IsCode(CardId.Destrier))
                return monsters.Any(c => Column(c) != Column(Card));
            if (Card.IsCode(CardId.Castellan))
                return monsters.Any(c => Math.Abs(Column(c) - Column(Card)) == 1)
                    || spells.Any(c => Math.Abs(Column(c) - Column(Card)) == 2);
            return monsters.Any();
        }

        // Seneschal changes sides before its mandatory trigger. The owner
        // of the resolving chain need not be the player choosing a Fairy.
        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(CardId.Seneschal, 3))
                return !enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)
                    && !enemyResolvedEffectIdList.Contains(_CardId.MaxxC);
            return base.OnSelectYesNo(desc);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == CardId.Seneschal || cardId == CardId.Enlisted) && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && hint == HintMsg.SpSummon && cards.All(c => c.Location == CardLocation.Extra))
            {
                if (link.IsActivateCode(CardId.Seneschal))
                    return Prefer(cards, min, max, CardId.Bastion, CardId.Shatranga, CardId.Destrier);
                if (link.IsActivateCode(CardId.Enlisted))
                    return Prefer(cards, min, max, CardId.Shatranga, CardId.Destrier, CardId.Bastion);
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (hint == HintMsg.Remove || hint == HintMsg.Disable || hint == HintMsg.Destroy)
            {
                if (source == CardId.Hyperion && cards.All(c => c.Location == CardLocation.Grave || c.Location == CardLocation.Hand))
                    return Prefer(cards, min, max, CardId.Enlisted, CardId.Bastion, CardId.Destrier);
                if (source == CardId.Hyperion)
                {
                    IList<ClientCard> live = Threat(cards.Where(HyperionTarget).ToList(), min, max);
                    if (live != null) return live;
                }
                if (source == CardId.Verdict && Duel.SolvingChainIndex >= 2 && min <= 1 && max >= 1)
                {
                    ChainInfo prior = Duel.CurrentChainInfo[Duel.SolvingChainIndex - 2];
                    if (prior.ActivatePlayer == 1 && cards.Contains(prior.RelatedCard))
                        return new[] { prior.RelatedCard };
                }
                if (source == CardId.Destrier || source == CardId.Bastion || source == CardId.Shatranga || source == CardId.Castellan
                    || source == CardId.Enlisted || source == CardId.ChaosAngel || source == CardId.Hyperion || source == CardId.Verdict || source == CardId.Legatia)
                {
                    // The gifted Seneschal supplies Verdict's fifth piece.
                    var others = cards.Where(c => c.Controller == 1 && (!c.IsFaceup() || !c.IsCode(CardId.Seneschal))).ToList();
                    return Threat(others, min, max) ?? Threat(cards, min, max);
                }
            }
            if (hint == HintMsg.AddToHand)
            {
                if (source == CardId.Terraforming)
                    return Prefer(cards, min, max, Hand(CardId.Problem) || Field(CardId.Problem) ? CardId.Endgame : CardId.Problem, CardId.Problem);
                if (source == CardId.Score || source == CardId.Disturbance)
                    return Prefer(cards, min, max, MissingStarter(), CardId.Verdict, CardId.Endgame, CardId.Problem, CardId.E4, CardId.Opposition);
                if (source == CardId.Destrier)
                {
                    int first = !_started.Contains(CardId.Score) && !Hand(CardId.Score) ? CardId.Score : MissingStarter();
                    return Prefer(cards, min, max, first, MissingStarter(), CardId.Endgame, CardId.Brilliant);
                }
                if (source == CardId.Shatranga)
                {
                    if (!DefaultCheckWhetherBotCanSearch())
                        return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(),
                            min, max, CardId.Verdict, CardId.E4, CardId.Disturbance);
                    bool opening = !Hand(CardId.E4) && !Body(CardId.Enlisted) && !Field(CardId.Endgame)
                        && (!Placed(CardId.Castellan) || (Duel.Player == 1 && Duel.Turn == 1));
                    return Prefer(cards, min, max, opening ? CardId.E4 : CardId.Verdict, CardId.Verdict, CardId.E4, CardId.Disturbance);
                }
            }
            if (source == CardId.Opposition)
            {
                if (hint == HintMsg.Select)
                    return Prefer(cards, min, max, CardId.Seneschal, Placement(source), CardId.Bastion, CardId.Castellan, CardId.Destrier);
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, CardId.Seneschal);
                if (hint == HintMsg.ToDeck)
                {
                    List<ClientCard> recover = OppositionReturns(cards).Take(max).ToList();
                    // A chain can remove every other choice after activation. Satisfy
                    // a mandatory minimum with a spell before giving up the Fairy.
                    if (recover.Count < min)
                        recover.AddRange(cards.Where(c => c.Controller == 0 && !recover.Contains(c))
                            .Distinct().OrderBy(Fairy).Take(min - recover.Count));
                    if (recover.Count >= min && recover.Count <= max)
                        return recover;
                }
            }
            if (source == CardId.Problem && cards.All(c => c.Location == CardLocation.Hand))
                return Prefer(cards, min, max, CardId.Disturbance, CardId.Verdict, CardId.Impulse, CardId.Purge, CardId.Brilliant, CardId.Goods, CardId.E4, CardId.Score, CardId.Problem, CardId.Opposition);
            if (hint == HintMsg.ToGrave)
            {
                if (source == CardId.Goods)
                    return Prefer(cards, min, max, DefaultCheckWhetherBotCanSearch() ? CardId.Disturbance : CardId.Verdict, CardId.Verdict, CardId.Brilliant);
                if (source == CardId.Castellan)
                    return Prefer(cards, min, max, Grave(CardId.Verdict) && DefaultCheckWhetherBotCanSearch()
                        ? CardId.Disturbance : CardId.Verdict, CardId.Verdict, CardId.Disturbance, CardId.Brilliant);
                if (source == CardId.Verdict || source == CardId.Brilliant)
                {
                    if (Body(CardId.Destrier) && Duel.Player == 1)
                    {
                        ClientCard body = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(CardId.Destrier)
                            && c.Location == CardLocation.MonsterZone);
                        if (body != null && min <= 1 && max >= 1)
                            return new[] { body };
                    }
                    return Prefer(cards, min, max, CardId.Problem, CardId.Disturbance, CardId.Brilliant, CardId.Score, CardId.E4);
                }
            }
            if (hint == HintMsg.ToDeck && (source == CardId.Score || source == CardId.Brilliant || source == CardId.Problem))
                return Prefer(cards, min, max, Enemy.GetMonsterCount() > 0 ? CardId.Shatranga : CardId.Bastion, CardId.Destrier, CardId.Shatranga, CardId.Bastion);
            if (hint == HintMsg.ToField)
            {
                if (source == CardId.E4 && cards.Any(c => c.IsCode(CardId.Problem, CardId.Endgame)))
                    return Prefer(cards, min, max, Pieces() >= 2 ? CardId.Endgame : CardId.Problem, CardId.Problem, CardId.Endgame);
                if (source == CardId.Bastion)
                    return Prefer(cards, min, max, CardId.Shatranga);
                if (source == CardId.Problem || source == CardId.Verdict || source == CardId.E4)
                    return Prefer(cards, min, max, Placement(source), CardId.Destrier, CardId.Castellan, CardId.Bastion, CardId.Shatranga);
            }
            if (hint == HintMsg.SpSummon)
            {
                if (source == CardId.E4)
                    return Prefer(cards, min, max, Placed(CardId.Castellan) ? CardId.Enlisted : CardId.Destrier, CardId.Enlisted, CardId.Destrier);
                if (source == CardId.Problem)
                    return Prefer(cards, min, max, CardId.Enlisted);
                if (source == CardId.Endgame || source == CardId.Brilliant)
                    return Prefer(cards, min, max, CardId.Shatranga, CardId.Destrier, CardId.Enlisted, CardId.Bastion);
            }
            if (source == CardId.Disturbance && hint == HintMsg.Control)
                return Prefer(cards, min, max, CardId.Enlisted, CardId.Bastion);
            return null;
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 1 && location == CardLocation.MonsterZone && Field(CardId.Endgame))
            {
                // Endgame lets us place opposing summons in a column a live
                // piece can banish on our next turn.
                foreach (ClientCard piece in Bot.GetFaceupMonsters().Where(c => !c.IsDisabled()))
                {
                    for (int seq = 0; seq < 5; seq++)
                    {
                        int distance = Math.Abs(Column(piece) - (4 - seq));
                        if ((available & (1 << seq)) != 0 && ((piece.IsCode(CardId.Bastion) && distance == 0)
                            || (piece.IsCode(CardId.Destrier) && distance > 0)
                            || (piece.IsCode(CardId.Castellan, CardId.Enlisted) && distance == 1)))
                            return 1 << seq;
                    }
                }
            }
            if (location == CardLocation.MonsterZone && player == 0)
            {
                if (cardId == CardId.Hyperion && (available & Zones.ExtraMonsterZones) != 0)
                    return (available & Zones.z5) != 0 ? Zones.z5 : Zones.z6;
                foreach (ClientCard target in Enemy.GetMonsters().OrderByDescending(c => c.IsFaceup() ? c.Attack : 0))
                {
                    for (int seq = 0; seq < 7; seq++)
                    {
                        int column = seq == 5 ? 1 : seq == 6 ? 3 : seq;
                        int distance = Math.Abs(column - Column(target));
                        if ((available & (1 << seq)) != 0 && ((cardId == CardId.Bastion && distance == 0)
                            || (cardId == CardId.Destrier && distance > 0)
                            || ((cardId == CardId.Castellan || cardId == CardId.Enlisted) && distance == 1)))
                            return 1 << seq;
                    }
                }
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }
    }
}
