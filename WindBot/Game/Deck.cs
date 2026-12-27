using System;
using System.Collections.Generic;
using System.IO;
using YGOSharp.OCGWrapper;

namespace WindBot.Game
{
    public class Deck
    {
        public IList<NamedCard> Cards { get; private set; }
        public IList<NamedCard> ExtraCards { get; private set; }
        public IList<NamedCard> SideCards { get; private set; }

        public Deck()
        {
            Cards = new List<NamedCard>();
            ExtraCards = new List<NamedCard>();
            SideCards = new List<NamedCard>();
        }

        private void AddNewCard(int cardId, bool sideDeck)
        {
            NamedCard newCard = NamedCard.Get(cardId);
            if (newCard == null)
                return;

            if (!sideDeck)
                AddCard(newCard);
            else
                SideCards.Add(newCard);
        }

        private void AddCard(NamedCard card)
        {
            if (card.IsExtraCard())
                ExtraCards.Add(card);
            else
                Cards.Add(card);
        }

        // Base64 of the YGOPro UpdateDeck payload, excluding the packet header.
        // An unknown ID must fail the entire override rather than shorten the list.
        public static Deck LoadFromCode(string code)
        {
            const int maxEncodedLength = ((8 + 4 * (60 + 15 + 15) + 2) / 3) * 4;
            if (string.IsNullOrWhiteSpace(code) || code.Length > maxEncodedLength)
                return null;

            byte[] payload;
            try
            {
                payload = Convert.FromBase64String(code);
            }
            catch (FormatException)
            {
                return null;
            }
            if (payload.Length < 12 || Convert.ToBase64String(payload) != code)
                return null;

            using (var reader = new BinaryReader(new MemoryStream(payload)))
            {
                int mainAndExtra = reader.ReadInt32();
                int side = reader.ReadInt32();
                if (mainAndExtra < 1 || mainAndExtra > 75 || side < 0 || side > 15
                    || payload.Length != 8 + 4 * (mainAndExtra + side))
                    return null;

                var deck = new Deck();
                for (int i = 0; i < mainAndExtra + side; ++i)
                {
                    int id = reader.ReadInt32();
                    NamedCard card = id > 0 ? NamedCard.Get(id) : null;
                    if (card == null)
                        return null;
                    if (i >= mainAndExtra)
                        deck.SideCards.Add(card);
                    else if (deck.ExtraCards.Count > 0 && !card.IsExtraCard())
                        return null;
                    else
                        deck.AddCard(card);
                }
                if (deck.Cards.Count == 0 || deck.Cards.Count > 60 || deck.ExtraCards.Count > 15)
                    return null;
                return deck;
            }
        }

        public static Deck Load(string name)
        {
            StreamReader reader = null;
            try
            {
                reader = new StreamReader(Program.ReadFile("Decks", name, "ydk"));

                Deck deck = new Deck();
                bool side = false;

                while (!reader.EndOfStream)
                {
                    string line = reader.ReadLine();
                    if (line == null)
                        continue;

                    line = line.Trim();
                    if (line.StartsWith("#"))
                        continue;
                    if (line.Equals("!side"))
                    {
                        side = true;
                        continue;
                    }

                    int id;
                    if (!int.TryParse(line, out id))
                        continue;

                    deck.AddNewCard(id, side);
                }

                reader.Close();

                if (deck.Cards.Count > 60)
                    return null;
                if (deck.ExtraCards.Count > 15)
                    return null;
                if (deck.SideCards.Count > 15)
                    return null;

                return deck;
            }
            catch (Exception)
            {
                reader?.Close();
                return null;
            }
        }
    }
}
