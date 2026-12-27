'use strict';

const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const test = require('node:test');
const {
    buildChallengeMatchups,
    buildRankingEntries,
    buildRegressionMatchups,
    buildTagEntries,
    getRegressionCatalog,
    inspectConfiguration,
    parseBotConfig,
} = require('../server/bot-config');
const { createDefaultArenaSettings } = require('../server/arena-settings');

const botConfig = `
!Dragon Bot
Name=Dragon Deck=Dragon Dialog=dragon
AI_LV4
!Quoted Bot
Name=Quoted Deck='Deck With Spaces' Dialog=quoted
AI_LV2
!Beginner Bot
AI_LV1
Name=Beginner Deck=Beginner Dialog=beginner
!Unleveled Bot
Name=Unleveled Deck=Unleveled Dialog=default
!Manual Bot
Name=Manual Deck=SELECT_DECKFILE Dialog=manual
`;

test('configuration inspection reports incomplete settings without throwing', () => {
    const settings = createDefaultArenaSettings();
    const result = inspectConfiguration(settings);

    assert.equal(result.valid, false);
    assert.equal(result.modes.ranking.valid, false);
    assert.ok(result.issues.includes('SRVPro host is not configured'));
    assert.ok(result.issues.includes('Current WindBot runtime directory is not configured'));
    assert.ok(result.issues.includes('Current bot.conf path is not configured'));
});

test('parseBotConfig parses supported entries and filters manual bots', () => {
    const bots = parseBotConfig(botConfig);
    assert.deepEqual([...bots.keys()], ['Dragon', 'Deck With Spaces', 'Beginner', 'Unleveled']);
    assert.deepEqual(bots.get('Dragon'), {
        aiLevel: 4,
        deck: 'Dragon',
        dialog: 'dragon',
        format: 'standard',
        label: 'Dragon Bot',
    });
    assert.equal(bots.get('Beginner').aiLevel, 1);
    assert.equal(bots.get('Unleveled').aiLevel, null);
});

test('WindBot JSON catalogs support repeated nicknames, deck names with spaces and explicit Rush format', () => {
    const settings = createDefaultArenaSettings();
    const botConfText = JSON.stringify({ windbots: [
        { name: 'WindBot', deck: 'Level VIII', dialog: 'default' },
        { name: 'WindBot', deck: 'Agents', dialog: 'Universal.EN', aiLevel: 4 },
        { name: 'Rush', deck: 'Mituzi', format: 'rush', aiLevel: 2 },
    ] });
    Object.assign(settings.windbots.current, { mode: 'remote', host: 'windbot', botConfText });
    const bots = parseBotConfig('\uFEFF' + botConfText);
    assert.equal(bots.get('Level VIII').label, 'Level VIII');
    assert.equal(bots.get('Level VIII').aiLevel, null);
    assert.equal(bots.get('Agents').dialog, 'Universal.EN');
    assert.equal(bots.get('Agents').aiLevel, 4);
    assert.equal(bots.get('Mituzi').format, 'rush');
    assert.equal(bots.get('Mituzi').aiLevel, 2);
    assert.throws(() => buildChallengeMatchups(settings, 'Agents', ['Mituzi']), /Rush Duel/);
    assert.deepEqual(buildChallengeMatchups(settings, 'Agents', ['Level VIII']).map(item => item.label), ['Level VIII']);
});

test('remote ranking orders rated decks first and excludes beginners and Rush from bulk runs', () => {
    const settings = createDefaultArenaSettings();
    const botConfText = JSON.stringify({ windbots: [
        { deck: 'Legacy' }, { deck: 'Beginner', aiLevel: 1 }, { deck: 'Specialty', aiLevel: null },
        { deck: 'Regular', aiLevel: 3 }, { deck: 'Expert', aiLevel: 5 },
        { deck: 'Mituzi', format: 'rush', aiLevel: 2 },
    ] });
    Object.assign(settings.windbots.current, { mode: 'remote', host: 'windbot', botConfText });
    assert.deepEqual(buildRankingEntries(settings, []).map(({ label, aiLevel }) => [label, aiLevel]), [
        ['Expert', 5], ['Regular', 3], ['Legacy', null], ['Specialty', null],
    ]);
    assert.equal(buildRankingEntries(settings, ['Beginner', 'Expert'])[0].aiLevel, 1);
});

test('malformed bot catalogs cannot create ambiguous participants or choose paths', () => {
    for (const text of ['{', '[]', '{}', '{"windbots":[]}', ...[
        [null], [{ deck: 'A', dialog: '../private' }], [{ deck: 'A', format: 'unknown' }],
        [{ deck: 'A' }, { deck: 'A' }], [{ deck: 'SELECT_DECKFILE' }],
        ...[true, '4', 0, -1, 1.5, Number.MAX_SAFE_INTEGER + 1].map(aiLevel => [{ deck: 'A', aiLevel }]),
    ].map(windbots => JSON.stringify({ windbots }))]) {
        assert.throws(() => parseBotConfig(text), /bots\.json/);
    }
});

test('parseBotConfig accepts MDPro4 quoted names and English dialogs', () => {
    const bots = parseBotConfig(`
!Mokey Mokey King
Name='Mokey Mokey King' Deck='MokeyMokeyKing' Dialog=Mokey.EN
AI_LV1 SUPPORT_MASTER_RULE_2020
!LV8
Name='Level VIII' Deck='Level VIII' Dialog=Swordsman.EN
AI_LV2 SUPPORT_MASTER_RULE_2020
!Select a deck
Name='Selected deck' Deck=SELECT_DECKFILE Dialog=Universal_4.EN
SELECT_DECKFILE
`);
    assert.deepEqual([...bots.keys()], ['MokeyMokeyKing', 'Level VIII']);
    assert.equal(bots.get('MokeyMokeyKing').dialog, 'Mokey.EN');
    assert.equal(bots.get('Level VIII').aiLevel, 2);
});

test('parseBotConfig marks Rush profiles and Standard challenge rejects them', () => {
    const settings = createDefaultArenaSettings();
    settings.windbots.current = {
        ...settings.windbots.current,
        botConfText: `${botConfig}\n!Rush Dragon\nName=Rush Deck=RushDragon Dialog=rush\nAI_RD2`,
        host: 'windbot-current.lan',
        mode: 'remote',
    };
    const bots = parseBotConfig(settings.windbots.current.botConfText);
    assert.equal(bots.get('RushDragon').format, 'rush');
    assert.equal(bots.get('RushDragon').aiLevel, 2);
    settings.windbots.old = {
        ...settings.windbots.current,
        host: 'windbot-old.lan',
        botConfText: settings.windbots.current.botConfText.replace('AI_LV2', 'AI_RD2'),
    };
    const mixed = [...parseBotConfig(settings.windbots.old.botConfText).values()]
        .find((entry) => entry.format === 'rush' && entry.deck !== 'RushDragon').deck;
    assert.throws(() => buildRegressionMatchups(settings, ['RushDragon']), /Rush Duel/);
    assert.throws(() => buildRegressionMatchups(settings, [mixed]), /Rush Duel/);
    assert.ok(buildRegressionMatchups(settings).every((entry) => ![mixed, 'RushDragon'].includes(entry.label)));
    assert.equal(inspectConfiguration(settings).decks.find((entry) => entry.deck === mixed).format, 'rush');
    assert.throws(() => buildChallengeMatchups(settings, 'RushDragon', ['Dragon']), /Rush Duel/);
    assert.throws(() => buildChallengeMatchups(settings, mixed, ['Dragon'], 'old'), /Rush Duel/);
    assert.deepEqual(buildChallengeMatchups(settings, 'ManualExecutor', []).map((item) => item.label), [
        'Dragon',
        'Deck With Spaces',
        'Unleveled',
    ]);
    assert.throws(
        () => buildChallengeMatchups(settings, 'ManualExecutor', ['RushDragon']),
        /Rush Duel decks cannot run in a Standard Arena experiment/,
    );
});

test('WindBot regression pairs every known rename in both directions and keeps endpoint deck names', () => {
    const source = fs.readFileSync(path.resolve(__dirname, '../../WindBot/Game/AI/DecksManager.cs'), 'utf8');
    const table = source.match(/DeckAliases\s*=[^{]*\{([\s\S]*?)\};/)[1];
    const pairs = [...table.matchAll(/\{\s*"([^"]+)",\s*"([^"]+)"\s*\}/g)].map(([, from, to]) => [from, to]);
    assert.ok(pairs.some(([from, to]) => from === 'Neko' && to === 'Yummy'));
    const settings = createDefaultArenaSettings();
    Object.assign(settings.windbots.current, {
        mode: 'remote', host: 'new.lan', botConfText: JSON.stringify({ windbots: pairs.map(([, deck]) => ({ deck })) }),
    });
    Object.assign(settings.windbots.old, {
        mode: 'remote', host: 'old.lan',
        botConfText: pairs.map(([deck]) => '!' + deck + '\nName=Bot Deck=' + deck + ' Dialog=default').join('\n'),
    });
    const forward = buildRegressionMatchups(settings);
    assert.equal(forward.length, pairs.length);
    for (const [from, to] of pairs) {
        assert.deepEqual(forward.find(m => m.label === to).competitors.map(c => c.deck), [to, from]);
    }
    const { current, old } = settings.windbots;
    settings.windbots = { current: old, old: current };
    const reverse = buildRegressionMatchups(settings, ['Neko']);
    assert.deepEqual(reverse[0].competitors.map(c => [c.deck, c.endpointHost]), [['Neko', 'old.lan'], ['Yummy', 'new.lan']]);
});

test('WindBot regression reserves exact names and keeps Rush decks out of renamed pairs', () => {
    const settings = createDefaultArenaSettings();
    const { current, old } = settings.windbots;
    Object.assign(current, { mode: 'remote', host: 'new.lan',
        botConfText: '{"windbots":[{"deck":"Yummy"},{"deck":"Neko"},{"deck":"Agents"}]}' });
    Object.assign(old, { mode: 'remote', host: 'old.lan',
        botConfText: '{"windbots":[{"deck":"Neko"},{"deck":"Agents1103","format":"rush"}]}' });
    assert.deepEqual(buildRegressionMatchups(settings).map(m => m.label), ['Neko']);
    assert.throws(() => buildRegressionMatchups(settings, ['Agents']), /Rush Duel/);
    old.botConfText = current.botConfText;
    assert.deepEqual(buildRegressionMatchups(settings, ['Yummy'])[0].competitors.map(c => c.deck), ['Yummy', 'Yummy']);
});

test('buildRegressionMatchups creates generalized competitors', (context) => {
    const tempDir = fs.mkdtempSync(path.join(os.tmpdir(), 'windbot-arena-bots-'));
    context.after(() => fs.rmSync(tempDir, { force: true, recursive: true }));
    const currentDir = path.join(tempDir, 'current');
    const oldDir = path.join(tempDir, 'old');
    for (const runtimeDir of [currentDir, oldDir]) {
        fs.mkdirSync(path.join(runtimeDir, 'Dialogs'), { recursive: true });
        fs.writeFileSync(path.join(runtimeDir, 'WindBot.exe'), 'fixture');
    }
    fs.writeFileSync(path.join(currentDir, 'Dialogs', 'dragon.json'), '{}');
    const currentBotConf = path.join(tempDir, 'current.conf');
    const oldBotConf = path.join(tempDir, 'old.conf');
    fs.writeFileSync(currentBotConf, botConfig);
    fs.writeFileSync(oldBotConf, botConfig.replace('Dragon Bot', 'Legacy Dragon'));

    const settings = createDefaultArenaSettings();
    settings.windbots.current = {
        ...settings.windbots.current,
        botConfPath: currentBotConf,
        runtimeDir: currentDir,
    };
    settings.windbots.old = {
        ...settings.windbots.old,
        botConfPath: oldBotConf,
        runtimeDir: oldDir,
    };
    const matchups = buildRegressionMatchups(settings, ['Dragon']);

    assert.equal(matchups.length, 1);
    assert.equal(matchups[0].competitors[0].rankName, 'C-Dragon Bot');
    assert.equal(matchups[0].competitors[1].rankName, 'B-Legacy Dragon');
    assert.equal(matchups[0].aiLevel, 4);
    assert.equal(matchups[0].competitors[0].dialog, 'dragon');
    assert.equal(matchups[0].competitors[1].dialog, null);

    const [challengeMatchup] = buildChallengeMatchups(
        settings,
        'Dragon — Legacy Dragon',
        ['Deck With Spaces'],
        'old',
    );
    assert.equal(challengeMatchup.competitors[0].endpointPort, 2398);
    assert.equal(challengeMatchup.competitors[0].executionMode, 'local');
    assert.equal(challengeMatchup.competitors[0].dialog, null);
    assert.equal(challengeMatchup.competitors[1].endpointPort, 2399);
    assert.equal(challengeMatchup.competitors[1].executionMode, 'local');
});

test('remote WindBot uses pasted bot.conf and remote endpoint', () => {
    const settings = createDefaultArenaSettings();
    settings.windbots.current = {
        ...settings.windbots.current,
        botConfText: botConfig,
        host: 'windbot-current.lan',
        mode: 'remote',
    };
    settings.windbots.old = {
        ...settings.windbots.old,
        botConfText: botConfig.replace('Dragon Bot', 'Legacy Dragon'),
        host: 'windbot-old.lan',
        mode: 'remote',
    };
    const [matchup] = buildRegressionMatchups(settings, ['Dragon']);
    assert.equal(matchup.competitors[0].endpointHost, 'windbot-current.lan');
    assert.equal(matchup.competitors[0].executionMode, 'remote');
    assert.equal(matchup.competitors[0].dialog, 'dragon');
});

test('catalog sorts AI levels descending while bulk selection excludes AI_LV1', () => {
    const settings = createDefaultArenaSettings();
    settings.windbots.current = {
        ...settings.windbots.current,
        botConfText: botConfig,
        host: 'windbot-current.lan',
        mode: 'remote',
    };
    settings.windbots.old = {
        ...settings.windbots.old,
        botConfText: botConfig,
        host: 'windbot-old.lan',
        mode: 'remote',
    };
    const catalog = getRegressionCatalog(settings);
    assert.deepEqual(catalog.map((item) => item.deck), [
        'Dragon',
        'Deck With Spaces',
        'Beginner',
        'Unleveled',
    ]);
    const matchups = buildRegressionMatchups(settings, []);
    assert.deepEqual(matchups.map((item) => item.label), [
        'Dragon',
        'Deck With Spaces',
        'Unleveled',
    ]);
    assert.equal(buildRegressionMatchups(settings, ['Beginner'])[0].label, 'Beginner');
});

test('challenge shares the target rank and keeps opponent bot names', () => {
    const settings = createDefaultArenaSettings();
    settings.windbots.current = {
        ...settings.windbots.current,
        botConfText: botConfig,
        host: 'windbot-current.lan',
        mode: 'remote',
    };
    settings.windbots.old = {
        ...settings.windbots.old,
        botConfText: botConfig.replace('Dragon Bot', 'Legacy Dragon'),
        host: 'windbot-old.lan',
        mode: 'remote',
    };
    const matchups = buildChallengeMatchups(settings, 'ManualExecutor', []);

    assert.deepEqual(matchups.map((item) => item.label), [
        'Dragon',
        'Deck With Spaces',
        'Unleveled',
    ]);
    assert.equal(matchups[0].competitors[0].deck, 'ManualExecutor');
    assert.equal(matchups[0].competitors[0].dialog, 'default');
    assert.equal(matchups[0].competitors[0].endpointHost, 'windbot-current.lan');
    assert.equal(matchups[0].competitors[0].rankName, 'ManualExecutor');
    assert.equal(matchups[0].competitors[1].rankName, 'Dragon Bot');
    assert.ok(matchups.every((item) => item.competitors[0].rankName === 'ManualExecutor'));
    assert.equal(new Set(matchups.flatMap((item) => item.competitors.map((bot) => bot.rankName))).size, 4);

    const [oldTargetMatchup] = buildChallengeMatchups(
        settings,
        'Dragon — Legacy Dragon',
        ['Deck With Spaces'],
        'old',
    );
    assert.equal(oldTargetMatchup.competitors[0].deck, 'Dragon');
    assert.equal(oldTargetMatchup.competitors[0].endpointHost, 'windbot-old.lan');
    assert.equal(oldTargetMatchup.competitors[0].botLabel, 'Legacy Dragon');
    assert.equal(oldTargetMatchup.competitors[1].endpointHost, 'windbot-current.lan');
    assert.equal(oldTargetMatchup.competitors[1].botLabel, 'Quoted Bot');

    const beginnerMatchups = buildChallengeMatchups(settings, 'Beginner', []);
    assert.ok(!beginnerMatchups.some((item) => item.label === 'Beginner'));

    const aliasSettings = structuredClone(settings);
    aliasSettings.windbots.current.botConfText += `
!Écclesia-Albaz
Name=Écclesia Deck=Albaz Dialog=ecclesia.zh-CN
AI_LV4
`;
    const [albazMatchup] = buildChallengeMatchups(
        aliasSettings,
        'Albaz — Écclesia-Albaz',
        ['Dragon'],
    );
    assert.equal(albazMatchup.competitors[0].deck, 'Albaz');
    assert.equal(albazMatchup.competitors[0].rankName, 'Albaz');

    const [longNameMatchup] = buildChallengeMatchups(
        settings, 'ManualExecutorWithAnExtremelyLongName', ['Dragon'],
    );
    assert.equal(longNameMatchup.competitors[0].deck, 'ManualExecutorWithAnExtremelyLongName');
    assert.match(longNameMatchup.competitors[0].rankName, /^ManualExec-[0-9a-f]{8}$/);
});

test('long MDPro4 labels retain their decks and display text with stable bounded participant names', () => {
    const labels = [
        'Ritual of Light and Darkness',
        'Rush Dragon Dragears',
        'Dinocarriage Dynarmix',
        'Ritual of Light and Dragons',
        '😀😀😀😀😀😀😀😀😀😀',
    ];
    const settings = createDefaultArenaSettings();
    for (const source of ['current', 'old']) {
        Object.assign(settings.windbots[source], {
            mode: 'remote', host: `${source}.example`,
            botConfText: labels.map((label, index) => (
                `!${label}\nName='${label}' Deck=Deck${index} Dialog=Universal.EN\nAI_LV2`
            )).join('\n'),
        });
    }
    const matchups = buildRegressionMatchups(settings);
    const names = matchups.flatMap((matchup) => matchup.competitors.map((bot) => bot.rankName));
    assert.equal(new Set(names).size, labels.length * 2);
    assert.ok(names.every((name) => name.length <= 19 && name.isWellFormed()));
    for (const matchup of matchups) {
        const index = Number(matchup.label.slice(4));
        assert.ok(matchup.competitors.every((bot) => bot.botLabel === labels[index]));
        assert.ok(matchup.competitors.every((bot) => bot.deck === `Deck${index}`));
    }
    assert.deepEqual(buildRegressionMatchups(settings), matchups);
    const challenge = buildChallengeMatchups(settings, 'Deck1', ['Deck0', 'Deck3']);
    assert.equal(challenge[0].competitors[0].rankName, 'Deck1');
    assert.equal(challenge[0].competitors[1].botLabel, labels[0]);
    assert.notEqual(challenge[0].competitors[1].rankName, challenge[1].competitors[1].rankName);
    assert.ok(challenge.every((matchup) => matchup.competitors[1].rankName.length <= 19));
});

test('ranking creates one current WindBot entry per selected deck', () => {
    const settings = createDefaultArenaSettings();
    settings.windbots.current = {
        ...settings.windbots.current,
        botConfText: botConfig,
        host: 'windbot-current.lan',
        mode: 'remote',
    };
    const entries = buildRankingEntries(settings, ['Dragon', 'Beginner']);
    assert.equal(entries.length, 2);
    assert.equal(entries[0].competitors.length, 1);
    assert.equal(entries[0].competitors[0].source, 'current');
    assert.equal(entries[0].competitors[0].rankName, 'Dragon Bot');
    assert.equal(entries[1].competitors[0].rankName, 'Beginner Bot');
    assert.notEqual(entries[0].competitors[0].rankName, entries[1].competitors[0].rankName);
    assert.throws(() => buildRankingEntries(settings, ['Dragon']), /requires at least two decks/);
});

test('tag smoke test creates one current WindBot entry for each candidate deck', () => {
    const settings = createDefaultArenaSettings();
    settings.windbots.current = {
        ...settings.windbots.current,
        botConfText: botConfig,
        host: 'windbot-current.lan',
        mode: 'remote',
    };
    const entries = buildTagEntries(settings, [
        'Dragon',
        'Deck With Spaces',
        'Beginner',
        'Unleveled',
    ]);

    assert.deepEqual(entries.map((entry) => entry.label), [
        'Dragon',
        'Deck With Spaces',
        'Beginner',
        'Unleveled',
    ]);
    assert.ok(entries.every((entry) => entry.competitors.length === 1));
    assert.ok(entries.every((entry) => entry.competitors[0].source === 'current'));
    assert.equal(buildTagEntries(settings, ['Dragon']).length, 1);
});

test('current-only modes remain available when the old WindBot is not configured', () => {
    const settings = createDefaultArenaSettings();
    settings.srvpros[0] = {
        ...settings.srvpros[0],
        host: 'srvpro.lan',
        password: 'password',
        username: 'admin',
    };
    settings.windbots.current = {
        ...settings.windbots.current,
        botConfText: botConfig,
        host: 'windbot-current.lan',
        mode: 'remote',
    };
    const inspection = inspectConfiguration(settings);
    assert.equal(inspection.modes.challenge.valid, true);
    assert.equal(inspection.modes.challengeOld.valid, false);
    assert.equal(inspection.modes.ranking.valid, true);
    assert.equal(inspection.modes.tag.valid, true);
    assert.equal(inspection.modes.regression.valid, false);
    assert.equal(inspection.currentDecks.length, 4);
    assert.equal(inspection.oldDecks.length, 0);
});
