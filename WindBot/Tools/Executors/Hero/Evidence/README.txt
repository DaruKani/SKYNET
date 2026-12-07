MDPro4 Deck Workshop: Hero

This is an experimental RDA-first C# 6 scaffold, not a completed playing bot.
The model is deliberately disabled. Card text and static script links do not
establish legal combos, correct selections, competitive strength or Rush support.

Files are relative to WindBot/ unless specified otherwise:
  Game/AI/Decks/HeroExecutor.cs
  Decks/AI_Hero.ydk
The UI downloads individual files; recreate these folders or copy each file to
its listed path. Deck source and .ydk wildcards already include these paths.
Keep analysis.txt and manifest.json with your authoring evidence outside source.

1. Read WindBot/Guides/ExecutorAuthoring.md and the live TheCrimsonKingExecutor.
2. Implement observations, pure model transitions, acceptance and every prompt.
   Use the report's exact scripts; prompt offsets are not effect paragraph IDs.
3. Preserve a baseline runtime, then copy the source and deck paths deliberately.
4. From the workspace root, diagnose/build with:
     python WindBot/Tools/bot_tool.py doctor
     python WindBot/Tools/bot_tool.py build --configuration Debug
     python WindBot/Tools/bot_tool.py build --configuration Release
     python WindBot/Tools/bot_tool.py check --database DeckWorkshop/Data/standard/cards.cdb --deck WindBot/Decks/AI_Hero.ydk --registration Hero --output Artifacts/Hero-runtime-check
   Windows requires Visual Studio MSBuild and the .NET Framework 4.8 targeting
   pack; on Linux use python3 in place of python and the documented Mono toolchain.
   Read WindBot/README.md
   for platform prerequisites and the actual validation limits.
   The runtime check loads SQLite, verifies the deck and compiled registration;
   its output directory must be new. It does not play a duel.
5. Keep maintained decision, prompt and reset fixtures in Tools/Executors/Hero/.
   Run them before connecting a real host.
   The existing RDA suite tests TheCrimsonKing, not your generated executor.
6. Use an explicitly configured database and compatible duel host. Choose
   Deck=Hero explicitly: [Deck(..., "Test")] excludes random selection.
   Configure Arena only after script-backed completion checks. Builds, model
   fixtures, actual duels and frozen Arena comparisons are separate evidence.

Optional roster entry after implementation and validation (append manually to
WindBot/BotWrapper/bot.conf; this export does not alter that file):
!Hero (experimental)
Name='Hero' Deck='Hero' Dialog=Universal.EN
Experimental executor; select explicitly
SUPPORT_MASTER_RULE_2020

Keep SKYNET training and policy separate. No checkpoint promotion or training
is performed by this workflow. Keep the original WindBot/YGOSharp attribution.
