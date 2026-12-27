// From a WindBot output directory in a Visual Studio Developer PowerShell:
// csc /langversion:6 /r:WindBot.exe /out:ClownCrewChecks.exe <path-to-this-file>
// .\ClownCrewChecks.exe <absolute-path-to-DeckWorkshop\Data\standard\cards.cdb>
// Synthetic observations only. The server supplies the legal offers in a duel.
using System;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using L = YGOSharp.OCGWrapper.Enums.CardLocation;

internal static class ClownCrewChecks
{
    private static Duel _duel;
    private static GameAI _ai;
    private static int _checks;

    private static void Start()
    {
        _duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1 };
        string[] lines = File.ReadAllLines("Decks/AI_ClownCrew.ydk");
        var main = lines.TakeWhile(x => x != "#extra").Where(x => x.Length > 0 && char.IsDigit(x[0]))
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        var extra = lines.SkipWhile(x => x != "#extra").Skip(1).TakeWhile(x => x != "!side")
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        if (main.Count != 40 || extra.Count != 15 || main.Concat(extra).Contains(null))
            throw new Exception("ClownCrew deck mismatch");
        _duel.Fields[0].Init(40, 0, 0);
        _duel.Fields[0].SetInitialDeck(main);
        _duel.Fields[1].Init(40, 0, 1);
        _duel.Fields[0].LifePoints = _duel.Fields[1].LifePoints = 8000;
        foreach (NamedCard card in extra)
            _duel.Fields[0].ExtraDeck.Add(Card(card.Id, L.Extra));
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false }), _duel);
        _ai.Executor = new ClownCrewExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static ClientCard Card(int id, L loc, int player = 0)
    {
        var card = new ClientCard(id, loc, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        foreach (string key in new[] { "Type", "Level", "Attack", "Defense", "Race" })
            typeof(ClientCard).GetProperty(key).SetValue(card, card.Data.GetType().GetProperty(key).GetValue(card.Data));
        return card;
    }

    private static ClientCard Put(int id, L loc, int seq = 0, int player = 0)
    {
        ClientCard card = Card(id, loc, player);
        _duel.AddCard(loc, card, player, seq, card.Position, id);
        return card;
    }

    private static void Link(ClientCard card, int offset = 0)
    {
        _duel.SolvingChainIndex = 0;
        _ai.OnChaining(card, card.Controller);
        _duel.LastChainPlayer = card.Controller;
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + offset));
    }

    private static void End()
    {
        _ai.OnChainEnd();
        _duel.SolvingChainIndex = 0;
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.LastChainPlayer = -1;
        _duel.NegatedChainIndexList.Clear();
    }

    private static int Pick(int hint, L location, params int[] ids)
    {
        return _ai.OnSelectCard(ids.Select(id => Card(id, location)).ToList(), 1, 1, hint, false).Single().Id;
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("OK " + name);
        _checks++;
    }


    const int Cuisine=14283055, Cook=46485778, Cake=26435595, Mala=83232904, Flair=42759961, Meteor=93172951, Diabolo=31533473, Rehearsal=20448151;
    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args.Single());
        Start();
        var cuisine = Put(Cuisine,L.Hand);
        Check(_ai.OnSelectEffectYn(cuisine,Cuisine*16),"starter live");
        _duel.Player=1;
        Check(!_ai.OnSelectEffectYn(cuisine,Cuisine*16),"no opponent-turn giveaway");
        _duel.Player=0;
        var cake = _duel.Fields[0].ExtraDeck.First(c=>c.IsCode(Cake));
        _duel.Fields[0].ExtraDeck.Remove(cake);
        Check(!_ai.OnSelectEffectYn(cuisine,Cuisine*16),"no missing Couverture");
        _duel.Fields[0].ExtraDeck.Add(cake);
        Link(Card(Cuisine,L.SpellZone));
        _duel.SolvingChainIndex=1;
        var cook=Card(Cook,L.Deck);
        Check(_ai.OnSelectCard(new[]{cake,cook},1,1,Cuisine*16+2,false).Single()==cook,"own field");
        Check(_ai.OnSelectCard(new[]{cook,cake},1,1,Cuisine*16+3,false).Single()==cake,"opponent field");
        End();
        Check(_ai.OnSelectOption(new[]{Cook*16+4,Cook*16+3})==1,"reversed option");
        Link(Card(Mala,L.SpellZone));
        _duel.SolvingChainIndex=1;
        _duel.NegatedChainIndexList.Add(1);
        _ai.OnChainSolved(1);
        End();
        Check(_ai.OnSelectEffectYn(cuisine,Cuisine*16),"negated summon restriction");
        Link(Card(Mala,L.SpellZone));
        _duel.SolvingChainIndex=1;
        _ai.OnChainSolved(1);
        End();
        Check(!_ai.OnSelectEffectYn(cuisine,Cuisine*16),"Malabarisme lock");
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(!_ai.OnSelectEffectYn(cuisine,Cuisine*16),"next turn still locked");
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(_ai.OnSelectEffectYn(cuisine,Cuisine*16),"lock expired");
        Link(Card(Rehearsal,L.Grave),1);
        _duel.SolvingChainIndex=1;
        var d=Card(Diabolo,L.MonsterZone);
        var m=Card(Meteor,L.MonsterZone);
        d.OpParam1=5;
        m.OpParam1=4;
        Check(_ai.OnSelectSum(new[]{m,d},new ClientCard[0],1,0,0,HintMsg.Release,false).Single()==d,"Ritual release Diabolo");
        Check(_ai.OnSelectSum(new[]{m},new ClientCard[0],1,0,0,HintMsg.Release,false).Single()==m,"fallback release");
        End();
        Start();
        var scale=Put(Cook,L.SpellZone);
        Check(!_ai.OnSelectEffectYn(scale,Cook*16),"no ritual");
        Put(Flair,L.MonsterZone);
        Check(_ai.OnSelectEffectYn(scale,Cook*16),"revive");
        Start();
        const int soiree = 70058649, bianco = 82159583, matinee = 57847269, fiends = 91237821;
        var trap = Put(soiree, L.SpellZone);
        _duel.Player = 1;
        _duel.Phase = DuelPhase.Draw;
        Check(!_ai.OnSelectEffectYn(trap, soiree * 16), "Preserve set Soiree during opponent draw");
        _duel.Phase = DuelPhase.Standby;
        Check(!_ai.OnSelectEffectYn(trap, soiree * 16), "Preserve set Soiree during standby");
        Link(Card(12580477, L.SpellZone, 1));
        _duel.LastChainTargets.Add(trap);
        Check(_ai.OnSelectEffectYn(trap, soiree * 16), "Use Soiree if targeted even before Main Phase");
        _duel.LastChainTargets.Clear();
        End();
        _duel.Phase = DuelPhase.Main1;
        Check(_ai.OnSelectEffectYn(trap, soiree * 16), "Soiree is live during Main Phase");
        Check(!_ai.OnSelectEffectYn(Card(soiree, L.Grave), soiree * 16 + 1), "No unsupported tribute");
        Put(bianco, L.Hand);
        Check(_ai.OnSelectEffectYn(Card(soiree,L.Grave), soiree * 16 + 1), "Soiree grave summons Biancaviso");
        Start();
        var flair = Put(Flair, L.Hand);
        var veiler = Put(97268402, L.Hand);
        Link(Card(Rehearsal, L.SpellZone));
        Check(_ai.OnSelectCard(new[] { flair, veiler }, 1, 1, HintMsg.Release, false).Single() == veiler,
            "Keep the Ritual when a spare monster can pay");
        Check(_ai.OnSelectCard(new[] { flair }, 1, 1, HintMsg.Release, false).Single() == flair,
            "Keep the one-monster route available");
        var xyz = Put(fiends, L.MonsterZone);
        Check(_ai.OnSelectCard(new[] { flair, veiler, xyz }, 1, 1, HintMsg.Release, false).Single() == xyz,
            "Fiends trigger beats spare hand cost");
        End();
        Start();
        Put(bianco, L.MonsterZone);
        Put(Flair, L.Grave);
        Put(Rehearsal, L.Grave);
        Link(Card(Meteor, L.Grave));
        Check(Pick(HintMsg.AddToHand, L.Grave, Mala, Flair) == Flair, "Meteor returns lost Ritual");
        End();
        Put(Flair, L.Hand);
        Link(Card(Meteor, L.Grave));
        Check(Pick(HintMsg.AddToHand, L.Grave, Flair, Mala) == Mala, "Recover Malabarisme with Ritual already available");
        End();
        Put(Diabolo, L.Grave);
        Put(soiree, L.SpellZone);
        Put(fiends, L.MonsterZone, 1);
        Link(Card(matinee, L.SpellZone));
        Check(Pick(HintMsg.SpSummon, L.Extra, Diabolo, Meteor) == Meteor, "Already set Soiree and Fiends enable Meteor");
        End();
        Check(!_ai.OnSelectEffectYn(Card(Rehearsal, L.Grave), Rehearsal * 16 + 1),
            "Do not treat Rank as Ritual material");
        Put(Meteor, L.MonsterZone, 2);
        Check(!_ai.OnSelectEffectYn(Card(Rehearsal, L.Grave), Rehearsal * 16 + 1),
            "Keep Meteor for the next tribute with Soiree already set");
        Put(Diabolo, L.MonsterZone, 3);
        Check(_ai.OnSelectEffectYn(Card(Rehearsal, L.Grave), Rehearsal * 16 + 1),
            "Ritual is useful with Diabolo available");
        Console.WriteLine("Passed " + _checks);
    }
}
