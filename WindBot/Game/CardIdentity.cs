using YGOSharp.OCGWrapper;

namespace WindBot.Game
{
    // Keep these lookups in Game so standalone and Solo use the same rules
    // without replacing the embedded client's database and locale handling.
    internal static class CardIdentity
    {
        public static int GetNonAltartCode(int id)
        {
            NamedCard card = NamedCard.Get(id);
            return card != null ? NonAltartCode(card) : id;
        }

        private static bool IsRushCode(int id)
        {
            return id >= 120000000 && id < 130000000;
        }

        public static int NonAltartCode(NamedCard card)
        {
            // Rush reprints can use distant IDs. The Rush CDB points them to the
            // original card even when their script delegates via RD.AlternateCard.
            if (IsRushCode(card.Id) && IsRushCode(card.Alias))
                return card.Alias;
            return NamedCard.IsAltartAlias(card.Id, card.Alias) ? card.Alias : card.Id;
        }

        public static int GetOriginalCodeRule(int id)
        {
            NamedCard card = NamedCard.Get(id);
            return card != null ? OriginalCodeRule(card) : id;
        }

        public static int OriginalCodeRule(NamedCard card)
        {
            if (card.Alias <= 0)
                return card.Id;
            if (NonAltartCode(card) != card.Id)
            {
                // An alternate printing can point to a card with a rule-name alias.
                int ruleCode = NamedCard.Get(card.Alias)?.Alias ?? 0;
                if (ruleCode > 0)
                    return ruleCode;
            }
            return card.Alias;
        }
    }
}
