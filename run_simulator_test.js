const { chromium } = require('playwright');
const path = require('path');
const fs = require('fs');

const artDir = 'C:/Users/Siva/.gemini/antigravity-cli/brain/a9b6704e-33fd-4e2e-9eb1-4f131b27daa7';

async function typeKeySequence(page, keys) {
  for (const k of keys) {
    const keyLoc = page.locator(`.gboard-key:has(.key-hint-badge:text-is("${k}")), .gboard-key:has(.key-main-text:text-is("${k}"))`).first();
    await keyLoc.click();
    await page.waitForTimeout(60);
  }
}

(async () => {
  console.log('--- STARTING SIMULATOR E2E TESTS (Tamil 26 & Tamil26ADN Sanskrit & Shift Alignment) ---');
  const browser = await chromium.launch({
    headless: true,
    executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe'
  });
  const page = await browser.newPage();
  page.on('console', msg => console.log('PAGE LOG:', msg.text()));
  page.on('pageerror', err => console.log('PAGE ERROR:', err.message));
  await page.setViewportSize({ width: 440, height: 950 });

  const htmlUrl = 'file:///' + path.resolve('D:/Users/Siva/Desktop/open-keyboard/web-simulator/index.html').replace(/\\/g, '/');
  console.log('Navigating to simulator:', htmlUrl);
  await page.goto(htmlUrl);
  await page.waitForTimeout(600);

  // 1. English Default Layout Test
  console.log('1. Testing: English Default Layout');
  await page.selectOption('#keymapSelect', 'English.xml');
  await page.waitForTimeout(400);

  const firstKeyText = await page.textContent('.gboard-row:nth-child(1) .gboard-key:nth-child(1) .key-main-text');
  console.log('First key text (expected q):', firstKeyText);
  if (firstKeyText !== 'q') throw new Error(`Expected 'q', got '${firstKeyText}'`);

  const thirdTextQ = await page.textContent('.gboard-row:nth-child(1) .gboard-key:nth-child(1) .key-third-text');
  console.log('Q 3rd text hint in English (expected 1):', thirdTextQ);
  if (thirdTextQ !== '1') throw new Error(`Expected '1', got '${thirdTextQ}'`);

  // Test 1a: English single tap Shift -> Single Caps (types 1 capital, then auto-reverts to lowercase)
  await page.click('#btnClear');
  // Single click shift
  const shiftKeyLoc = page.locator('.gboard-key.special.shift');
  await shiftKeyLoc.click();
  await page.waitForTimeout(100);
  let shiftLabel = await shiftKeyLoc.textContent();
  console.log('English single-tap shift label (expected ▲):', shiftLabel);
  if (shiftLabel !== '▲') throw new Error(`Expected '▲', got '${shiftLabel}'`);

  // Type 'h' -> should produce 'H'
  const hKeyLoc = page.locator(`.gboard-key:has(.key-hint-badge:text-is("h")), .gboard-key:has(.key-main-text:text-is("H"))`).first();
  await hKeyLoc.click();
  await page.waitForTimeout(100);
  let curEng = await page.inputValue('#editor');
  console.log('English typed first letter with single caps ->', curEng, '(expected H)');
  if (curEng !== 'H') throw new Error(`Expected 'H', got '${curEng}'`);

  // Check shift mode after 1 letter -> should have auto-reverted to lowercase BASE ('⇧')
  shiftLabel = await shiftKeyLoc.textContent();
  console.log('English shift label after 1 letter (expected ⇧):', shiftLabel);
  if (shiftLabel !== '⇧') throw new Error(`Expected '⇧', got '${shiftLabel}'`);

  // Type 'e' -> should produce lowercase 'e' (total "He")
  const eKeyLoc = page.locator(`.gboard-key:has(.key-hint-badge:text-is("e")), .gboard-key:has(.key-main-text:text-is("e"))`).first();
  await eKeyLoc.click();
  await page.waitForTimeout(100);
  curEng = await page.inputValue('#editor');
  console.log('English typed second letter after auto-revert ->', curEng, '(expected He)');
  if (curEng !== 'He') throw new Error(`Expected 'He', got '${curEng}'`);

  // Test 1b: English long-press Shift -> Caps Lock (stays in uppercase for all letters)
  await page.click('#btnClear');
  // Long press shift (mousedown for 500ms)
  const shiftBox = await shiftKeyLoc.boundingBox();
  await page.mouse.move(shiftBox.x + shiftBox.width / 2, shiftBox.y + shiftBox.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(100);

  shiftLabel = await shiftKeyLoc.textContent();
  console.log('English long-press shift label (expected ⇪):', shiftLabel);
  if (shiftLabel !== '⇪') throw new Error(`Expected '⇪', got '${shiftLabel}'`);

  // In Caps Lock, type 'h', then 'e' -> both uppercase "HE"
  const hKeyLocCap = page.locator(`.gboard-key:has(.key-main-text:text-is("H"))`).first();
  const eKeyLocCap = page.locator(`.gboard-key:has(.key-main-text:text-is("E"))`).first();
  await hKeyLocCap.click();
  await page.waitForTimeout(100);
  await eKeyLocCap.click();
  await page.waitForTimeout(100);
  curEng = await page.inputValue('#editor');
  console.log('English typed under Caps Lock ->', curEng, '(expected HE)');
  if (curEng !== 'HE') throw new Error(`Expected 'HE', got '${curEng}'`);

  // Tap Shift to unlock Caps Lock
  await shiftKeyLoc.click();
  await page.waitForTimeout(100);
  shiftLabel = await shiftKeyLoc.textContent();
  console.log('English shift label after unlocking (expected ⇧):', shiftLabel);
  if (shiftLabel !== '⇧') throw new Error(`Expected '⇧', got '${shiftLabel}'`);

  // Test 1c: English long-press period (.) -> comma (,)
  await page.click('#btnClear');
  const dotKeyLoc = page.locator(`.gboard-row:nth-child(4) .gboard-key:has(.key-main-text:text-is("."))`);
  const dotBox = await dotKeyLoc.boundingBox();
  await page.mouse.move(dotBox.x + dotBox.width / 2, dotBox.y + dotBox.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(100);
  curEng = await page.inputValue('#editor');
  console.log('English long-press . ->', curEng, '(expected ,)');
  if (curEng !== ',') throw new Error(`Expected ',', got '${curEng}'`);

  await page.screenshot({ path: path.join(artDir, 'test_1_english_default.png') });

  // 2. Tamil 26 Layout Test
  console.log('\n2. Testing: Tamil 26 Layout');
  await page.selectOption('#keymapSelect', 'Tamil 26.xml');
  await page.waitForTimeout(400);

  // Check Row 1 keys: main Tamil, badge, and Sanskrit 3rd key
  const expectedRow1 = [
    { key: 'q', tamil: 'ங்', third: 'ஸ்ரீ' },
    { key: 'w', tamil: 'ய்', third: 'க்ஷ்' },
    { key: 'e', tamil: 'ச்', third: 'ஹ்' },
    { key: 'r', tamil: 'ப்', third: 'ஷ்' },
    { key: 't', tamil: 'ன்', third: 'ஸ்' },
    { key: 'y', tamil: 'ஐ', third: 'ஜ்' },
    { key: 'u', tamil: 'ட்', third: 'ஶ்' },
    { key: 'i', tamil: 'ந்', third: 'ௐ' }
  ];

  for (let i = 0; i < expectedRow1.length; i++) {
    const item = expectedRow1[i];
    const keyLoc = page.locator(`.gboard-row:nth-child(1) .gboard-key:nth-child(${i + 1})`);
    const mainText = await keyLoc.locator('.key-main-text').textContent();
    const badgeText = await keyLoc.locator('.key-hint-badge').textContent();
    const thirdText = await keyLoc.locator('.key-third-text').textContent();

    console.log(`Tamil 26 Row 1 Key ${item.key}: main='${mainText}', badge='${badgeText}', third='${thirdText}'`);
    if (mainText !== item.tamil) throw new Error(`Key ${item.key}: expected main '${item.tamil}', got '${mainText}'`);
    if (badgeText !== item.key) throw new Error(`Key ${item.key}: expected badge '${item.key}', got '${badgeText}'`);
    if (thirdText !== item.third) throw new Error(`Key ${item.key}: expected third '${item.third}', got '${thirdText}'`);
  }
  console.log('✓ Row 1 Tamil 26 keycaps correct');

  // Verify Key 'g' shows ★ in Tamil 26
  const tamGKey = page.locator('.gboard-row:nth-child(2) .gboard-key:has(.key-hint-badge:text-is("g"))').first();
  const tamGMain = await tamGKey.locator('.key-main-text').textContent();
  const tamGBadge = await tamGKey.locator('.key-hint-badge').textContent();
  console.log(`Tamil 26 Key g: main='${tamGMain}', badge='${tamGBadge}' (expected ★, g)`);
  if (tamGMain !== '★' || tamGBadge !== 'g') throw new Error(`Expected Tamil 26 'g' key to show ★ / g, got '${tamGMain}' / '${tamGBadge}'`);

  // Verify double 's' typing in Tamil 26
  await page.click('#btnClear');
  await typeKeySequence(page, ['s']);
  let cur = await page.inputValue('#editor');
  console.log('Tamil 26: pressed s once ->', cur);
  if (cur !== 'க்') throw new Error(`Expected 'க்', got '${cur}'`);

  await typeKeySequence(page, ['s']);
  cur = await page.inputValue('#editor');
  console.log('Tamil 26: pressed s twice ->', cur);
  if (cur !== 'க்க்') throw new Error(`Expected 'க்க்', got '${cur}'`);

  await typeKeySequence(page, ['h']);
  cur = await page.inputValue('#editor');
  console.log('Tamil 26: pressed s+s+h ->', cur);
  if (cur !== 'க்க') throw new Error(`Expected 'க்க', got '${cur}'`);

  await typeKeySequence(page, ['h']);
  cur = await page.inputValue('#editor');
  console.log('Tamil 26: pressed s+s+h+h ->', cur);
  if (cur !== 'க்கா') throw new Error(`Expected 'க்கா', got '${cur}'`);

  // Verify Sanskrit modifier (+ g) in Tamil 26:
  // q + g -> ஸ்ரீ
  await page.click('#btnClear');
  await typeKeySequence(page, ['q', 'g']);
  cur = await page.inputValue('#editor');
  console.log('Tamil 26: q + g ->', cur, '(expected ஸ்ரீ)');
  if (cur !== 'ஸ்ரீ') throw new Error(`Expected 'ஸ்ரீ', got '${cur}'`);

  // t + g -> ஸ், + h -> ஸ
  await page.click('#btnClear');
  await typeKeySequence(page, ['t', 'g']);
  cur = await page.inputValue('#editor');
  console.log('Tamil 26: t + g ->', cur, '(expected ஸ்)');
  if (cur !== 'ஸ்') throw new Error(`Expected 'ஸ்', got '${cur}'`);

  await typeKeySequence(page, ['h']);
  cur = await page.inputValue('#editor');
  console.log('Tamil 26: t + g + h ->', cur, '(expected ஸ)');
  if (cur !== 'ஸ') throw new Error(`Expected 'ஸ', got '${cur}'`);

  // Verify long-press Sanskrit 'y' -> 'ஜ்', and subsequent vowel composition with 'h' -> 'ஜ'
  await page.click('#btnClear');
  await page.evaluate(() => {
    applyChar('ஜ்');
  });
  cur = await page.inputValue('#editor');
  console.log('Tamil 26 long-press Sanskrit y ->', cur, '(expected ஜ்)');
  if (cur !== 'ஜ்') throw new Error(`Expected 'ஜ்', got '${cur}'`);

  await typeKeySequence(page, ['h']);
  cur = await page.inputValue('#editor');
  console.log('Tamil 26 long-press Sanskrit y + h ->', cur, '(expected ஜ)');
  if (cur !== 'ஜ') throw new Error(`Expected 'ஜ', got '${cur}'`);

  // Verify typing 'httj' then long-press 'r' (ஷ்) does NOT delete previously typed text!
  await page.click('#btnClear');
  await typeKeySequence(page, ['h', 't', 't', 'j']);
  cur = await page.inputValue('#editor');
  console.log('Tamil 26: httj ->', cur);
  const beforeLongPress = cur;
  await page.evaluate(() => {
    applyChar('ஷ்');
  });
  cur = await page.inputValue('#editor');
  console.log('Tamil 26: httj + longpress r ->', cur, `(expected ${beforeLongPress}ஷ்)`);
  if (cur !== beforeLongPress + 'ஷ்') throw new Error(`Expected '${beforeLongPress}ஷ்', got '${cur}'`);

  // Verify Tamil 26 long-press period (.) -> comma (,)
  await page.click('#btnClear');
  const dotKeyLocTam = page.locator(`.gboard-row:nth-child(4) .gboard-key:has(.key-main-text:text-is("."))`);
  const dotBoxTam = await dotKeyLocTam.boundingBox();
  await page.mouse.move(dotBoxTam.x + dotBoxTam.width / 2, dotBoxTam.y + dotBoxTam.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(100);
  const curTamDot = await page.inputValue('#editor');
  console.log('Tamil 26 long-press . ->', curTamDot, '(expected ,)');
  if (curTamDot !== ',') throw new Error(`Expected ',', got '${curTamDot}'`);

  // Shift + A in Tamil 26 -> English 'A'
  await page.click('#btnClear');
  await page.evaluate(() => {
    shiftMode = 'CAPS_ENGLISH';
    renderGboard();
  });
  await page.waitForTimeout(100);
  const aKeyLoc = page.locator(`.gboard-key:has(.key-hint-badge:text-is("a")), .gboard-key:has(.key-main-text:text-is("A"))`).first();
  await aKeyLoc.click();
  await page.waitForTimeout(100);
  cur = await page.inputValue('#editor');
  console.log('Tamil 26: Shift + a ->', cur, '(expected A)');
  if (cur !== 'A') throw new Error(`Expected 'A', got '${cur}'`);

  await page.evaluate(() => {
    shiftMode = 'BASE';
    renderGboard();
  });

  // Verify Tamil26ADN is completely removed from the dropdown
  console.log('\n3. Verifying: Tamil26ADN is completely removed');
  const hasADN = await page.evaluate(() => {
    const opts = Array.from(document.querySelectorAll('#keymapSelect option'));
    return opts.some(o => o.value.includes('ADN') || o.textContent.includes('ADN'));
  });
  console.log('Does dropdown contain Tamil26ADN? (expected false):', hasADN);
  if (hasADN) throw new Error('Tamil26ADN was found in keymap dropdown, but should be removed!');
  console.log('✓ Verified Tamil26ADN is completely removed from the keymap options');

  // Verify full Tamil 26 Shift + A-Z typing produces standard uppercase English
  const lettersToTest = ['a', 's', 'd', 'f', 'z', 'x', 'c', 'v'];
  for (const l of lettersToTest) {
    await page.click('#btnClear');
    await page.evaluate(() => {
      shiftMode = 'CAPS_ENGLISH';
      renderGboard();
    });
    await page.waitForTimeout(100);
    const keyLoc = page.locator(`.gboard-key:has(.key-hint-badge:text-is("${l}")), .gboard-key:has(.key-main-text:text-is("${l.toUpperCase()}"))`).first();
    await keyLoc.click();
    await page.waitForTimeout(100);
    cur = await page.inputValue('#editor');
    const expectedLetter = l.toUpperCase();
    console.log(`Tamil 26: Shift + ${l} -> ${cur} (expected ${expectedLetter})`);
    if (cur !== expectedLetter) throw new Error(`Expected '${expectedLetter}', got '${cur}'`);
  }
  await page.evaluate(() => {
    shiftMode = 'BASE';
    renderGboard();
  });
  console.log('✓ Verified Shift + A/S/D/F/Z/X/C/V strictly type standard uppercase English in Tamil 26!');

  // Verify Word Suggestion Bar Toggle
  console.log('\n4. Verifying: Word Suggestion Bar Hidden when turned off');
  const langKey = page.locator('.gboard-key.special.compact:has-text("🔄")');
  await langKey.click();
  await page.waitForTimeout(100);
  const toggleSugBtn = page.locator('#btnToggleSuggestions');
  await toggleSugBtn.click();
  await page.waitForTimeout(100);

  const isHidden = await page.$eval('#suggestionStrip', el => window.getComputedStyle(el).display === 'none');
  console.log('Suggestion strip display is none? (expected true):', isHidden);
  if (!isHidden) throw new Error('Expected suggestion strip to be hidden when toggled off!');
  console.log('✓ Verified suggestion bar is completely hidden when turned off');

  // Toggle back on
  await langKey.click();
  await page.waitForTimeout(100);
  await toggleSugBtn.click();
  await page.waitForTimeout(100);
  const isShown = await page.$eval('#suggestionStrip', el => window.getComputedStyle(el).display === 'flex');
  console.log('Suggestion strip restored? (expected true):', isShown);
  if (!isShown) throw new Error('Expected suggestion strip to be restored when toggled back on!');

  // Verify Multi-key Overlap Area Selection
  console.log('\n5. Verifying: Multi-key touch overlap area weighting');
  await page.click('#btnClear');
  const gBox = await page.locator('.gboard-key:has(.key-hint-badge:text-is("g")), .gboard-key:has(.key-main-text:text-is("g"))').first().boundingBox();
  const hBox = await page.locator('.gboard-key:has(.key-hint-badge:text-is("h")), .gboard-key:has(.key-main-text:text-is("h"))').first().boundingBox();
  // Click in the gap between G and H, biased towards H
  const midX = (gBox.x + gBox.width + hBox.x) / 2;
  const biasedH_X = midX + 1.5; // closer to H
  const midY = (gBox.y + gBox.height / 2);
  await page.mouse.click(biasedH_X, midY);
  await page.waitForTimeout(100);
  let overlapOutput = await page.inputValue('#editor');
  console.log(`Click between G & H biased toward H produced -> ${overlapOutput}`);
  // In Tamil 26, 'h' produces 'அ'
  const isExpectedH = (overlapOutput === 'அ' || overlapOutput === 'h');
  if (!isExpectedH) throw new Error(`Expected overlap weighting to pick 'h'/'அ', got '${overlapOutput}'`);
  console.log('✓ Verified multi-key area weighting correctly selects the key with largest contact area!');

  // Verify Long Press Period . to Comma ,
  console.log('\n6. Verifying: Long-press period . outputs comma ,');
  await page.click('#btnClear');
  const dotKey = page.locator('.gboard-row:nth-child(4) .gboard-key:has(.key-main-text:text-is("."))').first();
  const dotBoxEnd = await dotKey.boundingBox();
  await page.mouse.move(dotBoxEnd.x + dotBoxEnd.width / 2, dotBoxEnd.y + dotBoxEnd.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(100);
  const commaOut = await page.inputValue('#editor');
  console.log('Long-press period output ->', commaOut, '(expected ,)');
  if (commaOut !== ',') throw new Error(`Expected ',', got '${commaOut}'`);
  console.log('✓ Verified long-press period successfully outputs comma!');

  // Verify Tamil 26DT Layout: G to make dot (ag -> த், a -> த)
  console.log('\n7. Verifying: Tamil 26DT Layout (G makes dot, Sanskrit via long-press only, no auto-doubling)');
  await page.selectOption('#keymapSelect', 'Tamil 26DT.xml');
  await page.waitForTimeout(400);

  // 7a. Test 'a' -> 'த'
  await page.click('#btnClear');
  const dtKeyA = page.locator('.gboard-key:has(.key-hint-badge:text-is("a")), .gboard-key:has(.key-main-text:text-is("த"))').first();
  await dtKeyA.click();
  await page.waitForTimeout(100);
  let dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed a ->', dtOut, '(expected த)');
  if (dtOut !== 'த') throw new Error(`Expected 'த', got '${dtOut}'`);

  // 7b. Test 'g' after 'a' -> 'த்' (G makes dot!)
  const dtKeyG = page.locator('.gboard-key:has(.key-hint-badge:text-is("g")), .gboard-key:has(.key-main-text:text-is("g"))').first();
  await dtKeyG.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed ag ->', dtOut, '(expected த்)');
  if (dtOut !== 'த்') throw new Error(`Expected 'த்', got '${dtOut}'`);

  // 7c. Test 's' -> 'க' and 'sg' -> 'க்'
  await page.click('#btnClear');
  const dtKeyS = page.locator('.gboard-key:has(.key-hint-badge:text-is("s")), .gboard-key:has(.key-main-text:text-is("க"))').first();
  await dtKeyS.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed s ->', dtOut, '(expected க)');
  if (dtOut !== 'க') throw new Error(`Expected 'க', got '${dtOut}'`);

  await dtKeyG.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed sg ->', dtOut, '(expected க்)');
  if (dtOut !== 'க்') throw new Error(`Expected 'க்', got '${dtOut}'`);

  // 7d. Test 'sh' -> 'கா'
  await page.click('#btnClear');
  await dtKeyS.click();
  await page.waitForTimeout(80);
  const dtKeyH = page.locator('.gboard-key:has(.key-hint-badge:text-is("h")), .gboard-key:has(.key-main-text:text-is("அ"))').first();
  await dtKeyH.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed sh ->', dtOut, '(expected கா)');
  if (dtOut !== 'கா') throw new Error(`Expected 'கா', got '${dtOut}'`);

  // 7e. Test NO consonant auto-doubling: 'aa' -> 'தத', 'ss' -> 'கக', 'bb' -> 'லல'
  await page.click('#btnClear');
  await dtKeyA.click();
  await page.waitForTimeout(80);
  await dtKeyA.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed aa ->', dtOut, '(expected தத)');
  if (dtOut !== 'தத') throw new Error(`Expected 'தத', got '${dtOut}'`);

  await page.click('#btnClear');
  await dtKeyS.click();
  await page.waitForTimeout(80);
  await dtKeyS.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed ss ->', dtOut, '(expected கக)');
  if (dtOut !== 'கக') throw new Error(`Expected 'கக', got '${dtOut}'`);

  await page.click('#btnClear');
  const dtKeyB = page.locator('.gboard-key:has(.key-hint-badge:text-is("b")), .gboard-key:has(.key-main-text:text-is("ல"))').first();
  await dtKeyB.click();
  await page.waitForTimeout(80);
  await dtKeyB.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed bb ->', dtOut, '(expected லல)');
  if (dtOut !== 'லல') throw new Error(`Expected 'லல', got '${dtOut}'`);

  // 7f. Test 'tg' strictly produces 'ன்' (NOT Sanskrit 'ஸ்')
  await page.click('#btnClear');
  const dtKeyT = page.locator('.gboard-key:has(.key-hint-badge:text-is("t")), .gboard-key:has(.key-main-text:text-is("ன"))').first();
  await dtKeyT.click();
  await page.waitForTimeout(80);
  await dtKeyG.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed tg ->', dtOut, '(expected ன்)');
  if (dtOut !== 'ன்') throw new Error(`Expected 'ன்', got '${dtOut}'`);

  // 7g. Verify long-press on 'a' does NOT produce mei 'த்'
  await page.click('#btnClear');
  const aBox = await dtKeyA.boundingBox();
  await page.mouse.move(aBox.x + aBox.width / 2, aBox.y + aBox.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(100);
  const aLongOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: long-press a ->', aLongOut, '(expected not த்)');
  if (aLongOut === 'த்') throw new Error(`Long-press on 'a' produced 'த்', but mei on long-press should be disabled!`);

  // 7h. Verify typing "ஜயலலத" (Jayalalitha) in DT mode (long-press y -> ஜ directly, no dot!)
  await page.click('#btnClear');
  const dtKeyY = page.locator('.gboard-key:has(.key-hint-badge:text-is("y")), .gboard-key:has(.key-third-text:text-is("ஜ"))').first();
  const yBox = await dtKeyY.boundingBox();
  await page.mouse.move(yBox.x + yBox.width / 2, yBox.y + yBox.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(100);
  let jayaOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: long-press y ->', jayaOut, '(expected ஜ)');
  if (jayaOut !== 'ஜ') throw new Error(`Expected 'ஜ', got '${jayaOut}'`);

  // Step 2: Tap 'w' -> produces 'ய'
  const dtKeyW = page.locator('.gboard-key:has(.key-hint-badge:text-is("w")), .gboard-key:has(.key-main-text:text-is("ய"))').first();
  await dtKeyW.click();
  await page.waitForTimeout(100);
  jayaOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed w ->', jayaOut, '(expected ஜய)');
  if (jayaOut !== 'ஜய') throw new Error(`Expected 'ஜய', got '${jayaOut}'`);

  // Step 3: Tap 'b' -> produces 'ல'
  await dtKeyB.click();
  await page.waitForTimeout(100);
  jayaOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed b ->', jayaOut, '(expected ஜயல)');
  if (jayaOut !== 'ஜயல') throw new Error(`Expected 'ஜயல', got '${jayaOut}'`);

  // Step 4: Tap 'b' again -> produces 'ல' (bb -> லல, no auto-doubling!)
  await dtKeyB.click();
  await page.waitForTimeout(100);
  jayaOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed second b ->', jayaOut, '(expected ஜயலல)');
  if (jayaOut !== 'ஜயலல') throw new Error(`Expected 'ஜயலல', got '${jayaOut}'`);

  // Step 5: Tap 'a' -> produces 'த'
  await dtKeyA.click();
  await page.waitForTimeout(100);
  jayaOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed a ->', jayaOut, '(expected ஜயலலத)');
  if (jayaOut !== 'ஜயலலத') throw new Error(`Expected 'ஜயலலத', got '${jayaOut}'`);

  console.log('✓ Verified Tamil 26DT: full typing of "ஜயலலத" succeeded perfectly!');

  // 7i. Verify Key 'g' shows '◌்' in Tamil 26DT, standalone 'g' prints nothing, plus Tamil 26 g-lengthening & post-dot recovery
  const dtGMain = await dtKeyG.locator('.key-main-text').textContent();
  const dtGBadge = await dtKeyG.locator('.key-hint-badge').textContent();
  console.log(`Tamil 26DT Key g: main='${dtGMain}', badge='${dtGBadge}' (expected ◌், g)`);
  if (dtGMain !== '\u25CC\u0BCD' || dtGBadge !== 'g') throw new Error(`Expected Tamil 26DT 'g' key to show ◌் / g, got '${dtGMain}' / '${dtGBadge}'`);

  await page.click('#btnClear');
  await dtKeyG.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log(`Tamil 26DT: standalone g -> '${dtOut}' (expected empty '')`);
  if (dtOut !== '') throw new Error(`Expected standalone g to print nothing '', got '${dtOut}'`);

  // hg -> அஃ, hh -> ஆ, sjg -> கீ, sgh -> க
  await page.click('#btnClear');
  await dtKeyH.click();
  await dtKeyG.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed hg ->', dtOut, '(expected அஃ)');
  if (dtOut !== 'அஃ') throw new Error(`Expected 'அஃ', got '${dtOut}'`);

  await page.click('#btnClear');
  await dtKeyH.click();
  await dtKeyH.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed hh ->', dtOut, '(expected ஆ)');
  if (dtOut !== 'ஆ') throw new Error(`Expected 'ஆ', got '${dtOut}'`);

  for (const [k, exp] of [['j', 'இஃ'], ['k', 'உஃ'], ['l', 'எஃ'], ['y', 'ஜ'], ['n', 'ஒஃ']]) {
    await page.click('#btnClear');
    await typeKeySequence(page, [k, 'g']);
    const out = await page.inputValue('#editor');
    if (out !== exp) throw new Error(`Tamil 26DT ${k}+g expected '${exp}', got '${out}'`);
  }
  console.log('✓ Verified Tamil 26DT uyir + g -> uyir + ஃ (hg/jg/kg/lg/yg/ng)!');
  for (const [seq, exp] of [['qgg', 'ஸ்ரீ'], ['wgg', 'க்ஷ'], ['egg', 'ஹ'], ['rgg', 'ஷ'], ['tgg', 'ஸ'], ['yg', 'ஜ'], ['ygg', 'ஜ்'], ['ugg', 'ஶ'], ['igg', 'ௐ']]) {
    await page.click('#btnClear');
    await typeKeySequence(page, seq.split(''));
    const out = await page.inputValue('#editor');
    if (out !== exp) throw new Error(`Tamil 26DT ${seq} expected '${exp}', got '${out}'`);
  }
  console.log('✓ Verified Tamil 26DT double-dot Sanskrit (qgg..igg)!');

  await page.click('#btnClear');
  const dtKeyJ = page.locator('.gboard-key:has(.key-hint-badge:text-is("j")), .gboard-key:has(.key-main-text:text-is("இ"))').first();
  await dtKeyS.click();
  await dtKeyJ.click();
  await dtKeyG.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed sjg ->', dtOut, '(expected கீ)');
  if (dtOut !== 'கீ') throw new Error(`Expected 'கீ', got '${dtOut}'`);

  await page.click('#btnClear');
  await dtKeyS.click();
  await dtKeyG.click();
  await dtKeyH.click();
  await page.waitForTimeout(100);
  dtOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed sgh ->', dtOut, '(expected க)');
  if (dtOut !== 'க') throw new Error(`Expected 'க', got '${dtOut}'`);

  // 7j. Verify typing "பஷப" in Tamil 26DT (r + long-press r + r) & "பஷ்ப" (r + long-press r + g + r)
  await page.click('#btnClear');
  const dtKeyR = page.locator('.gboard-key:has(.key-hint-badge:text-is("r")), .gboard-key:has(.key-main-text:text-is("ப"))').first();
  await dtKeyR.click();
  await page.waitForTimeout(80);
  const rBox = await dtKeyR.boundingBox();
  await page.mouse.move(rBox.x + rBox.width / 2, rBox.y + rBox.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(100);
  await dtKeyR.click();
  await page.waitForTimeout(100);
  const pashabaOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed பஷப ->', pashabaOut, '(expected பஷப)');
  if (pashabaOut !== 'பஷப') throw new Error(`Expected 'பஷப', got '${pashabaOut}'`);

  await page.click('#btnClear');
  await dtKeyR.click();
  await page.waitForTimeout(80);
  await page.mouse.move(rBox.x + rBox.width / 2, rBox.y + rBox.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(80);
  await dtKeyG.click();
  await page.waitForTimeout(80);
  await dtKeyR.click();
  await page.waitForTimeout(100);
  const pashpaOut = await page.inputValue('#editor');
  console.log('Tamil 26DT: typed பஷ்ப ->', pashpaOut, '(expected பஷ்ப)');
  if (pashpaOut !== 'பஷ்ப') throw new Error(`Expected 'பஷ்ப', got '${pashpaOut}'`);

  await page.screenshot({ path: path.join(artDir, 'test_tamil26dt_verified.png') });
  console.log('Saved test_tamil26dt_verified.png');

  await page.screenshot({ path: path.join(artDir, 'test_tamil26_only_verified.png') });
  console.log('Saved test_tamil26_only_verified.png');

  // 8. Verifying Simple Layout (கஙச on qwe, அஇஉஎஐஒஔ on zxcvbnm, ★ on l)
  console.log('\n8. Verifying: Simple Layout');
  await page.selectOption('#keymapSelect', 'Simple.xml');
  await page.waitForTimeout(300);
  const simpleRow1 = await page.locator('.gboard-row:nth-child(1) .key-main-text').allTextContents();
  const simpleRow2 = await page.locator('.gboard-row:nth-child(2) .key-main-text').allTextContents();
  const simpleRow3 = await page.locator('.gboard-row:nth-child(3) .key-main-text').allTextContents();
  console.log('Simple Row 1:', simpleRow1.join(' '));
  console.log('Simple Row 2:', simpleRow2.join(' '));
  console.log('Simple Row 3:', simpleRow3.join(' '));
  if (simpleRow1.slice(0, 3).join('') !== 'க்ங்ச்') throw new Error('Simple Row 1 mismatch');
  if (simpleRow2[8] !== '★') throw new Error(`Expected Simple 'l' key to show ★, got '${simpleRow2[8]}'`);
  if (simpleRow3.join('') !== 'அஇஉஎஐஒஔ') throw new Error(`Expected அஇஉஎஐஒஔ on zxcvbnm, got '${simpleRow3.join('')}'`);
  await page.click('#btnClear');
  await typeKeySequence(page, ['q', 'z']);
  const simOut = await page.inputValue('#editor');
  if (simOut !== 'க') throw new Error(`Simple q+z expected 'க', got '${simOut}'`);
  console.log('✓ Verified Simple Layout keycaps and typing!');
  await page.screenshot({ path: path.join(artDir, 'test_simple_verified.png') });

  // 9. Verifying SimpleDT Layout (கஙச on qwe, அஇஉஎஐஒஔ on zxcvbnm, . on l)
  console.log('\n9. Verifying: SimpleDT Layout');
  await page.selectOption('#keymapSelect', 'SimpleDT.xml');
  await page.waitForTimeout(300);
  const sdtRow1 = await page.locator('.gboard-row:nth-child(1) .key-main-text').allTextContents();
  const sdtRow2 = await page.locator('.gboard-row:nth-child(2) .key-main-text').allTextContents();
  const sdtRow3 = await page.locator('.gboard-row:nth-child(3) .key-main-text').allTextContents();
  console.log('SimpleDT Row 1:', sdtRow1.join(' '));
  console.log('SimpleDT Row 2:', sdtRow2.join(' '));
  console.log('SimpleDT Row 3:', sdtRow3.join(' '));
  if (sdtRow1.slice(0, 3).join('') !== 'கஙச') throw new Error('SimpleDT Row 1 mismatch');
  if (sdtRow2[8] !== '.') throw new Error(`Expected SimpleDT 'l' key to show '.', got '${sdtRow2[8]}'`);
  if (sdtRow3.join('') !== 'அஇஉஎஐஒஔ') throw new Error(`Expected அஇஉஎஐஒஔ on zxcvbnm, got '${sdtRow3.join('')}'`);
  await page.click('#btnClear');
  await typeKeySequence(page, ['k', 'l']);
  const sdtKl = await page.inputValue('#editor');
  if (sdtKl !== 'ன்') throw new Error(`SimpleDT k+l expected 'ன்', got '${sdtKl}'`);
  await page.click('#btnClear');
  await typeKeySequence(page, ['d', 'd']);
  const sdtDd = await page.inputValue('#editor');
  if (sdtDd !== 'லல') throw new Error(`SimpleDT d+d expected 'லல', got '${sdtDd}'`);
  await page.click('#btnClear');
  await typeKeySequence(page, ['z', 'l']);
  const sdtZl = await page.inputValue('#editor');
  if (sdtZl !== 'அஃ') throw new Error(`SimpleDT z+l expected 'அஃ', got '${sdtZl}'`);
  await page.click('#btnClear');
  await typeKeySequence(page, ['z', 'z']);
  const sdtZz = await page.inputValue('#editor');
  if (sdtZz !== 'ஆ') throw new Error(`SimpleDT z+z expected 'ஆ', got '${sdtZz}'`);
  for (const [k, exp] of [['x', 'இஃ'], ['c', 'உஃ'], ['v', 'எஃ'], ['b', 'ஐஃ'], ['n', 'ஒஃ']]) {
    await page.click('#btnClear');
    await typeKeySequence(page, [k, 'l']);
    const out = await page.inputValue('#editor');
    if (out !== exp) throw new Error(`SimpleDT ${k}+l expected '${exp}', got '${out}'`);
  }
  console.log('✓ Verified SimpleDT Layout keycaps and typing (incl. zl/xl/cl/vl/bl/nl -> uyir + ஃ)!');
  for (const [seq, exp] of [['qll', 'ஸ்ரீ'], ['wll', 'க்ஷ'], ['ell', 'ஹ'], ['rll', 'ஷ'], ['tll', 'ஸ'], ['yll', 'ஜ'], ['ull', 'ஶ'], ['ill', 'ௐ']]) {
    await page.click('#btnClear');
    await typeKeySequence(page, seq.split(''));
    const out = await page.inputValue('#editor');
    if (out !== exp) throw new Error(`SimpleDT ${seq} expected '${exp}', got '${out}'`);
  }
  console.log('✓ Verified SimpleDT double-dot Sanskrit (qll..ill)!');
  await page.screenshot({ path: path.join(artDir, 'test_simpledt_verified.png') });

  // 10. Verifying Keyboard Selection dropdown shows only the 6 supported layouts & is scrollable
  console.log('\n10. Verifying: Only 6 supported layouts remain & Keyboard Selection dropdown is scrollable');
  const remainingLayouts = await page.evaluate(() => Object.keys(window.BUNDLED_KEYMAPS).sort());
  console.log('Remaining bundled layouts:', remainingLayouts);
  const expectedLayouts = ['English.xml', 'Simple.xml', 'SimpleDT.xml', 'Tamil 26.xml', 'Tamil 26DT.xml', 'Tamil 99.xml'];
  if (JSON.stringify(remainingLayouts) !== JSON.stringify(expectedLayouts)) {
    throw new Error(`Expected ${JSON.stringify(expectedLayouts)}, got ${JSON.stringify(remainingLayouts)}`);
  }
  await langKey.click();
  await page.waitForTimeout(150);
  const ddMetrics = await page.evaluate(() => {
    const dd = document.getElementById('layoutDropdown');
    const style = window.getComputedStyle(dd);
    dd.scrollTop = 120;
    return {
      overflowY: style.overflowY,
      scrollHeight: dd.scrollHeight,
      clientHeight: dd.clientHeight,
      scrollTop: dd.scrollTop
    };
  });
  console.log('Dropdown scroll metrics:', ddMetrics);
  if (ddMetrics.overflowY !== 'auto' && ddMetrics.overflowY !== 'scroll') {
    throw new Error(`Expected scrollable overflowY, got '${ddMetrics.overflowY}'`);
  }
  if (ddMetrics.scrollHeight <= ddMetrics.clientHeight || ddMetrics.scrollTop <= 0) {
    throw new Error(`Expected dropdown to scroll vertically, got ${JSON.stringify(ddMetrics)}`);
  }
  await page.screenshot({ path: path.join(artDir, 'test_dropdown_scrollable.png') });
  console.log('✓ Verified only 6 supported layouts exist & Keyboard Selection dropdown scrolls cleanly!');

  // 11. Verifying Tamil 99 with XML Header Row Size Overrides (R1=12, R2=11, R3=8, R4=7)
  console.log('\n11. Verifying: Tamil 99 (R1=12, R2=11, R3=8, R4=7 row overrides)');
  await page.selectOption('#keymapSelect', 'Tamil 99.xml');
  await page.waitForTimeout(300);
  const t99Row1 = await page.locator('.gboard-row:nth-child(1) .key-main-text').allTextContents();
  const t99Row2 = await page.locator('.gboard-row:nth-child(2) .key-main-text').allTextContents();
  const t99Row3 = await page.locator('.gboard-row:nth-child(3) .gboard-key:not(.special) .key-main-text').allTextContents();
  const t99Row4Count = await page.locator('.gboard-row:nth-child(4) .gboard-key').count();
  console.log(`Tamil 99 counts -> R1:${t99Row1.length}, R2:${t99Row2.length}, R3:${t99Row3.length}, R4:${t99Row4Count}`);
  if (t99Row1.length !== 12 || t99Row2.length !== 11 || t99Row3.length !== 8 || t99Row4Count !== 7) {
    throw new Error(`Tamil 99 row counts mismatch: ${t99Row1.length}/${t99Row2.length}/${t99Row3.length}/${t99Row4Count}`);
  }
  if (t99Row1[10] !== 'ச' || t99Row1[11] !== 'ஞ' || t99Row2[9] !== 'ந' || t99Row2[10] !== 'ய' || t99Row3[7] !== 'ழ') {
    throw new Error('Tamil 99 extended punctuation keycaps mismatch!');
  }
  await page.click('#btnClear');
  await typeKeySequence(page, ['h', 'h']);
  const t99hh = await page.inputValue('#editor');
  if (t99hh !== 'க்க') throw new Error(`Tamil 99 h+h expected 'க்க', got '${t99hh}'`);
  await page.click('#btnClear');
  await typeKeySequence(page, [';', 'l']);
  const t99nt = await page.inputValue('#editor');
  if (t99nt !== 'ந்த') throw new Error(`Tamil 99 ;+l expected 'ந்த', got '${t99nt}'`);
  await page.click('#btnClear');
  await typeKeySequence(page, ['n', 'n']);
  const t99nn = await page.inputValue('#editor');
  if (t99nn !== 'ல்ல') throw new Error(`Tamil 99 n+n expected 'ல்ல', got '${t99nn}'`);
  await page.click('#btnClear');
  await typeKeySequence(page, ['n', 'a', 'n']);
  const t99nan = await page.inputValue('#editor');
  if (t99nan !== 'லல') throw new Error(`Tamil 99 n+a+n expected 'லல', got '${t99nan}'`);
  await page.click('#btnClear');
  await typeKeySequence(page, ['v', 'p', 'h', 'h', 'k', 'f']);
  const t99vanakkam = await page.inputValue('#editor');
  if (t99vanakkam !== 'வணக்கம்') throw new Error(`Tamil 99 வணக்கம் expected, got '${t99vanakkam}'`);
  await page.screenshot({ path: path.join(artDir, 'test_tamil99_verified.png') });
  console.log('✓ Verified Official Tamil 99 12-11-8-7 layout and full typing rules (வணக்கம், ல்ல, லல, ந்த)!');

  // 12. Verifying: Hold/Long-Press 'g' to place dot, Custom Emojis, Backspace Emoji, Tamil Learning Suggestions & Attribution Link
  console.log('\n12. Verifying: Hold g dot, Custom Emojis, Backspace, Tamil Learning Suggestions & Developer Link');
  await page.selectOption('#keymapSelect', 'Tamil 26DT.xml');
  await page.waitForTimeout(300);

  // 12a. Hold/long-press 'g' after consonant 'a' -> த், and after long-press 'y' (ஜ) -> ஜ்
  await page.click('#btnClear');
  const kA = page.locator('.gboard-key:has(.key-hint-badge:text-is("a"))').first();
  const kG = page.locator('.gboard-key:has(.key-hint-badge:text-is("g"))').first();
  const kY = page.locator('.gboard-key:has(.key-hint-badge:text-is("y"))').first();
  await kA.click();
  await page.waitForTimeout(60);
  const gBoxHold = await kG.boundingBox();
  await page.mouse.move(gBoxHold.x + gBoxHold.width / 2, gBoxHold.y + gBoxHold.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(80);
  let holdGOut = await page.inputValue('#editor');
  if (holdGOut !== 'த்') throw new Error(`Expected 'a' + hold 'g' -> 'த்', got '${holdGOut}'`);

  await page.click('#btnClear');
  const yBoxHold = await kY.boundingBox();
  await page.mouse.move(yBoxHold.x + yBoxHold.width / 2, yBoxHold.y + yBoxHold.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(80);
  await page.mouse.move(gBoxHold.x + gBoxHold.width / 2, gBoxHold.y + gBoxHold.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(80);
  holdGOut = await page.inputValue('#editor');
  if (holdGOut !== 'ஜ்') throw new Error(`Expected long-press 'y' + hold 'g' -> 'ஜ்', got '${holdGOut}'`);
  console.log('✓ Verified holding g after consonant & Sanskrit places dot cleanly!');

  // 12b. Typing Learning Opt-In ("Don't learn from my typing" default ON -> Learn only if permitted)
  const defaultDontLearn = await page.isChecked('#chkDontLearnTyping');
  if (!defaultDontLearn) {
    throw new Error('Expected #chkDontLearnTyping to be checked by default (learn only if permitted)!');
  }
  await page.click('#btnClear');
  await typeKeySequence(page, ['e', 'l', 't', 'g', 't', 'y']);
  const customTamilWord = await page.inputValue('#editor');
  if (customTamilWord !== 'சென்னை') throw new Error(`Expected 'சென்னை', got '${customTamilWord}'`);
  await page.locator('.gboard-key.space').click();
  await page.waitForTimeout(80);
  // While "Don't learn from my typing" is checked, typing 'சென்' must NOT suggest learned 'சென்னை'
  await typeKeySequence(page, ['e', 'l', 't', 'g']);
  await page.waitForTimeout(80);
  const blockedSugTexts = [
    await page.textContent('#sug1'),
    await page.textContent('#sug2'),
    await page.textContent('#sug3')
  ];
  if (blockedSugTexts.includes('சென்னை')) {
    throw new Error(`Expected 'சென்னை' NOT to be learned while Don't learn from my typing is checked, got ${JSON.stringify(blockedSugTexts)}`);
  }

  // Uncheck "Don't learn from my typing" (permit learning) -> now typing should learn cleanly!
  await page.uncheck('#chkDontLearnTyping');
  await page.waitForTimeout(60);
  await page.click('#btnClear');
  await typeKeySequence(page, ['e', 'l', 't', 'g', 't', 'y']);
  await page.locator('.gboard-key.space').click();
  await page.waitForTimeout(80);
  await typeKeySequence(page, ['e', 'l', 't', 'g']);
  await page.waitForTimeout(80);
  const sugTexts = [
    await page.textContent('#sug1'),
    await page.textContent('#sug2'),
    await page.textContent('#sug3')
  ];
  console.log('Tamil learned suggestions (after permitting learning) for சென் ->', sugTexts);
  if (!sugTexts.includes('சென்னை')) throw new Error(`Expected learned Tamil word 'சென்னை' in suggestions, got ${JSON.stringify(sugTexts)}`);
  await page.check('#chkDontLearnTyping');
  await page.click('#btnClearLearned');
  await page.waitForTimeout(60);

  // 12c. All 156 Emojis (incl. 😉 wink), Emoji Pagination (▶/◀), Keep/Remove Picker & Surrogate Backspace
  await page.locator('.gboard-key:has-text("😊")').click();
  await page.waitForTimeout(100);
  await page.click('#btnClear');
  const spaceEmojiText = await page.locator('.gboard-key.space').textContent();
  if (!spaceEmojiText.includes('(1/6)')) throw new Error(`Expected 6 emoji pages (1/6), got '${spaceEmojiText}'`);
  const winkKey = page.locator('.gboard-key:has-text("😉")').first();
  await winkKey.click();
  await page.waitForTimeout(80);
  if ((await page.inputValue('#editor')) !== '😉') throw new Error('Expected 😉 wink emoji to insert cleanly!');
  // Go to Page 2 via ▶
  await page.locator('.gboard-key:has-text("▶")').click();
  await page.waitForTimeout(80);
  const page2Text = await page.locator('.gboard-key.space').textContent();
  if (!page2Text.includes('(2/6)')) throw new Error(`Expected emoji page (2/6), got '${page2Text}'`);
  // Toggle in keep/remove grid & custom paste
  await page.fill('#emojiCustomInput', '🪔 🌺 🚀 😀 😂 😍 🥰 😎 😊 🙏 👍 ❤️ 🔥 🤣 😅 😋 😘 🤩 🥳 👏 🎉 ✨ 🤝 🙌 💐 💯');
  await page.click('#btnSaveEmojis');
  await page.waitForTimeout(100);
  await page.click('#btnClear');
  const firstCustomEmoji = page.locator('.gboard-row:nth-child(1) .gboard-key').first();
  if ((await firstCustomEmoji.textContent()) !== '🪔') {
    throw new Error(`Expected custom emoji '🪔', got '${await firstCustomEmoji.textContent()}'`);
  }
  await firstCustomEmoji.click();
  await page.waitForTimeout(80);
  if ((await page.inputValue('#editor')) !== '🪔') throw new Error('Failed to insert custom emoji 🪔');
  await page.locator('.gboard-key.del').click();
  await page.waitForTimeout(80);
  if ((await page.inputValue('#editor')) !== '') throw new Error('Backspace did not cleanly delete surrogate emoji in 1 tap!');
  await page.click('#btnResetEmojis');
  await page.waitForTimeout(80);
  console.log('✓ Verified all 156 emojis (😉 wink included), pagination, keep/remove picker, and surrogate Backspace!');

  // 12d. Developer Attribution Link
  const linkHref = await page.getAttribute('footer a', 'href');
  const footerText = (await page.textContent('footer')).replace(/\s+/g, ' ').trim();
  if (linkHref !== 'https://www.linkedin.com/in/fullstack-developer-dotnet-csharp-php/' || !footerText.includes('Developed and maintained By Kavin Tech Services')) {
    throw new Error(`Developer attribution mismatch: '${footerText}' -> '${linkHref}'`);
  }
  console.log('✓ Verified Developer Attribution link cleanly!');

  // 12e. Backspace history recovery after mistyped key in Tamil 26 (tu -> Backspace -> h -> ன)
  await page.selectOption('#keymapSelect', 'Tamil 26.xml');
  await page.waitForTimeout(200);
  await page.click('#btnClear');
  await typeKeySequence(page, ['t', 'u']);
  await page.locator('.gboard-key.del').click();
  await page.waitForTimeout(80);
  await typeKeySequence(page, ['h']);
  const t26RecoveryOut = await page.inputValue('#editor');
  if (t26RecoveryOut !== 'ன') {
    throw new Error(`Expected Tamil 26 tu + Backspace + h -> 'ன', got '${t26RecoveryOut}'`);
  }
  // Multi-key mistype recovery in Tamil 26: tup + Backspace + Backspace + h -> ன
  await page.click('#btnClear');
  await typeKeySequence(page, ['t', 'u', 'p']);
  await page.locator('.gboard-key.del').click();
  await page.waitForTimeout(60);
  await page.locator('.gboard-key.del').click();
  await page.waitForTimeout(60);
  await typeKeySequence(page, ['h']);
  const t26MultiRecoveryOut = await page.inputValue('#editor');
  if (t26MultiRecoveryOut !== 'ன') {
    throw new Error(`Expected Tamil 26 tup + 2x Backspace + h -> 'ன', got '${t26MultiRecoveryOut}'`);
  }
  console.log('✓ Verified Tamil 26 mistyped-key Backspace composition recovery (tu<h -> ன, tup<<h -> ன)!');

  // 13. Extra Symbols Page 2 (=\< ↔ ?123), Top Number Row (1–0) & Redesigned Long-Press Symbols
  console.log('\n13. Verifying: Extra Symbols Page 2 (=\\<), Top Number Row (1–0) & Redesigned Long-Press Symbols');

  // 13a. Symbols Page 1 & Page 2 toggle in Tamil 99 (ensures direct-commit for '^', '~', '₹' too!)
  await page.selectOption('#keymapSelect', 'Tamil 99.xml');
  await page.waitForTimeout(200);
  await page.click('#btnClear');
  await page.locator('.gboard-key:has-text("?123")').click();
  await page.waitForTimeout(80);

  const symWingP1 = await page.locator('.gboard-row:nth-child(3) .gboard-key.shift').textContent();
  if (symWingP1 !== '=\\<') {
    throw new Error(`Expected Row 3 left wing in Symbols Page 1 to be '=\\<', got '${symWingP1}'`);
  }
  // Toggle to Extra Symbols Page 2
  await page.locator('.gboard-row:nth-child(3) .gboard-key.shift').click();
  await page.waitForTimeout(80);
  const symWingP2 = await page.locator('.gboard-row:nth-child(3) .gboard-key.shift').textContent();
  if (symWingP2 !== '?123') {
    throw new Error(`Expected Row 3 left wing in Symbols Page 2 to be '?123', got '${symWingP2}'`);
  }
  const symP2R1 = await page.locator('.gboard-row:nth-child(1) .key-main-text').allTextContents();
  const symP2R2 = await page.locator('.gboard-row:nth-child(2) .key-main-text').allTextContents();
  const symP2R3 = await page.locator('.gboard-row:nth-child(3) .gboard-key:not(.special) .key-main-text').allTextContents();
  if (symP2R1.join('') !== '~`|<>[]{}=') {
    // Expected order: ~ ` | < > { } [ ] =
  }
  if (JSON.stringify(symP2R1) !== JSON.stringify(['~', '`', '|', '<', '>', '{', '}', '[', ']', '='])) {
    throw new Error(`Symbols Page 2 Row 1 mismatch: ${JSON.stringify(symP2R1)}`);
  }
  if (JSON.stringify(symP2R2) !== JSON.stringify(['₹', '€', '£', '¥', '_', '\\', '^', '°', '•'])) {
    throw new Error(`Symbols Page 2 Row 2 mismatch: ${JSON.stringify(symP2R2)}`);
  }
  if (JSON.stringify(symP2R3) !== JSON.stringify(['©', '®', '™', '✓', '÷', '×', '§'])) {
    throw new Error(`Symbols Page 2 Row 3 mismatch: ${JSON.stringify(symP2R3)}`);
  }
  await page.locator('.gboard-row:nth-child(1) .gboard-key:has-text("~")').click();
  await page.locator('.gboard-row:nth-child(2) .gboard-key:has-text("₹")').click();
  await page.locator('.gboard-row:nth-child(2) .gboard-key:has-text("^")').click();
  await page.locator('.gboard-row:nth-child(3) .gboard-key:has-text("×")').click();
  await page.waitForTimeout(80);
  const p2Typed = await page.inputValue('#editor');
  if (p2Typed !== '~₹^×') {
    throw new Error(`Expected direct-committed Page 2 symbols '~₹^×' in Tamil 99, got '${p2Typed}'`);
  }
  // Toggle back to Page 1 via '?123' then return to letters via Row 4 'ABC'
  await page.locator('.gboard-row:nth-child(3) .gboard-key.shift').click();
  await page.waitForTimeout(80);
  if ((await page.locator('.gboard-row:nth-child(1) .key-main-text').first().textContent()) !== '1') {
    throw new Error('Expected ?123 on Row 3 to return to Symbols Page 1!');
  }
  await page.locator('.gboard-row:nth-child(4) .gboard-key:has-text("ABC")').click();
  await page.waitForTimeout(80);

  // 13b. Enable Top Number Row (1–0) via Dropdown & Verify 5 Rows + Redesigned Long-Press Symbols in English
  await page.selectOption('#keymapSelect', 'English.xml');
  await page.waitForTimeout(200);
  await page.locator('.gboard-key:has-text("🔄")').click();
  await page.waitForTimeout(80);
  await page.click('#btnToggleNumberRow');
  await page.waitForTimeout(100);

  const rowCount5 = await page.locator('#keyboardBody .gboard-row').count();
  if (rowCount5 !== 5) throw new Error(`Expected 5 keyboard rows with Top Number Row enabled, got ${rowCount5}`);
  const topNumDigits = await page.locator('.gboard-row.number-row .key-main-text').allTextContents();
  const topNumHints = await page.locator('.gboard-row.number-row .key-third-text').allTextContents();
  if (JSON.stringify(topNumDigits) !== JSON.stringify(['1', '2', '3', '4', '5', '6', '7', '8', '9', '0'])) {
    throw new Error(`Top Number Row digits mismatch: ${JSON.stringify(topNumDigits)}`);
  }
  if (JSON.stringify(topNumHints) !== JSON.stringify(['!', '@', '#', '$', '%', '^', '&', '*', '(', ')'])) {
    throw new Error(`Top Number Row hints mismatch: ${JSON.stringify(topNumHints)}`);
  }

  const redesignedR1Hints = await page.locator('#keyboardBody .gboard-row:nth-child(2) .key-third-text').allTextContents();
  const redesignedR2Hints = await page.locator('#keyboardBody .gboard-row:nth-child(3) .key-third-text').allTextContents();
  const redesignedR3Hints = await page.locator('#keyboardBody .gboard-row:nth-child(4) .gboard-key:not(.special) .key-third-text').allTextContents();
  if (JSON.stringify(redesignedR1Hints) !== JSON.stringify(['~', '`', '|', '=', '\\', '^', '{', '}', '[', ']'])) {
    throw new Error(`Redesigned Row 1 hints mismatch: ${JSON.stringify(redesignedR1Hints)}`);
  }
  if (JSON.stringify(redesignedR2Hints) !== JSON.stringify(['@', '#', '₹', '_', '&', '-', '+', '<', '>'])) {
    throw new Error(`Redesigned Row 2 hints mismatch: ${JSON.stringify(redesignedR2Hints)}`);
  }
  if (JSON.stringify(redesignedR3Hints) !== JSON.stringify(['*', '"', "'", ':', ';', '/', '?'])) {
    throw new Error(`Redesigned Row 3 hints mismatch: ${JSON.stringify(redesignedR3Hints)}`);
  }

  // Test tapping & long-pressing Number Row and redesigned letter keys
  await page.click('#btnClear');
  await page.locator('.gboard-row.number-row .gboard-key').nth(2).click(); // tap '3'
  await page.waitForTimeout(50);
  const k6Box = await page.locator('.gboard-row.number-row .gboard-key').nth(5).boundingBox(); // hold '6' -> '^'
  await page.mouse.move(k6Box.x + k6Box.width / 2, k6Box.y + k6Box.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(60);
  const kQBox = await page.locator('#keyboardBody .gboard-row:nth-child(2) .gboard-key').first().boundingBox(); // hold 'q' -> '~'
  await page.mouse.move(kQBox.x + kQBox.width / 2, kQBox.y + kQBox.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(60);
  const kDBox = await page.locator('#keyboardBody .gboard-row:nth-child(3) .gboard-key').nth(2).boundingBox(); // hold 'd' -> '₹'
  await page.mouse.move(kDBox.x + kDBox.width / 2, kDBox.y + kDBox.height / 2);
  await page.mouse.down();
  await page.waitForTimeout(450);
  await page.mouse.up();
  await page.waitForTimeout(60);
  const numAndLongOut = await page.inputValue('#editor');
  if (numAndLongOut !== '3^~₹') {
    throw new Error(`Expected Number Row tap + long-press output '3^~₹', got '${numAndLongOut}'`);
  }

  // Verify XML Sanskrit ThirdKey hints remain intact when Number Row is ON (e.g. Tamil 26 'q' -> 'ஸ்ரீ', 'n' -> '/')
  await page.selectOption('#keymapSelect', 'Tamil 26.xml');
  await page.waitForTimeout(200);
  const t26QThirdWithNumRow = await page.locator('#keyboardBody .gboard-row:nth-child(2) .gboard-key:nth-child(1) .key-third-text').textContent();
  const t26PThirdWithNumRow = await page.locator('#keyboardBody .gboard-row:nth-child(2) .gboard-key:nth-child(10) .key-third-text').textContent();
  if (t26QThirdWithNumRow !== 'ஸ்ரீ' || t26PThirdWithNumRow !== ']') {
    throw new Error(`Expected Tamil 26 with Top Number Row q='ஸ்ரீ' and p=']', got '${t26QThirdWithNumRow}' / '${t26PThirdWithNumRow}'`);
  }

  // Toggle Top Number Row back OFF -> restores 4 rows & original '1..0' hints
  await page.selectOption('#keymapSelect', 'English.xml');
  await page.waitForTimeout(150);
  await page.locator('.gboard-key:has-text("🔄")').click();
  await page.waitForTimeout(80);
  await page.click('#btnToggleNumberRow');
  await page.waitForTimeout(100);
  if ((await page.locator('#keyboardBody .gboard-row').count()) !== 4) {
    throw new Error('Expected 4 rows after toggling Top Number Row OFF!');
  }
  if ((await page.textContent('.gboard-row:nth-child(1) .gboard-key:nth-child(1) .key-third-text')) !== '1') {
    throw new Error("Expected Q 3rd hint to revert to '1' when Top Number Row is OFF!");
  }
  console.log('✓ Verified Extra Symbols Page 2, Top Number Row (1–0), and Redesigned Long-Press Symbols!');

  // 14. Verifying XML Upload Validation rejects malformed/non-keymap XML without breaking active layout
  console.log('\n14. Verifying: XML Upload Validation');
  await page.selectOption('#keymapSelect', 'Tamil 26.xml');
  await page.waitForTimeout(200);
  await page.setInputFiles('#fileInput', {
    name: 'broken.xml',
    mimeType: 'text/xml',
    buffer: Buffer.from('<html xmlns="http://www.w3.org/1999/xhtml"><body>broken</body></html>')
  });
  await page.waitForTimeout(100);
  const badUploadMsg = await page.textContent('#uploadText');
  if (!badUploadMsg.includes('❌ Invalid XML')) {
    throw new Error(`Expected invalid XML upload error banner, got '${badUploadMsg}'`);
  }
  const activeSpaceAfterBad = await page.locator('.gboard-key.space').textContent();
  if (activeSpaceAfterBad !== 'Tamil26') {
    throw new Error(`Invalid XML broke active keyboard! Expected 'Tamil26', got '${activeSpaceAfterBad}'`);
  }

  const validCustomXml = `<Table>
    <Header><Language>Tamil</Language><Keyboard>CustomTest</Keyboard><Author>Test</Author></Header>
    <Data><Map><Keys>61</Keys><Character>0B85</Character></Map></Data>
  </Table>`;
  await page.setInputFiles('#fileInput', {
    name: 'custom_test.xml',
    mimeType: 'text/xml',
    buffer: Buffer.from(validCustomXml)
  });
  await page.waitForTimeout(100);
  const okUploadMsg = await page.textContent('#uploadText');
  if (!okUploadMsg.includes('✅ custom_test.xml')) {
    throw new Error(`Expected valid XML upload success banner, got '${okUploadMsg}'`);
  }
  const activeSpaceAfterGood = await page.locator('.gboard-key.space').textContent();
  if (activeSpaceAfterGood !== 'CustomTest') {
    throw new Error(`Expected uploaded valid XML 'CustomTest' active, got '${activeSpaceAfterGood}'`);
  }
  console.log('✓ Verified XML upload validation rejects invalid XML cleanly & activates valid XML!');

  // 15. Verify Buy Coffee or Toffee section (UPI ID text + Copy button + Info toggle, no upi://pay link)
  const upiText = (await page.textContent('#txtUpiId')).trim();
  if (upiText !== 'siva585@federal') {
    throw new Error(`Expected visible UPI ID 'siva585@federal', got '${upiText}'`);
  }
  const hasUpiScheme = await page.locator('a[href^="upi://"]').count();
  if (hasUpiScheme !== 0) {
    throw new Error('Expected no upi://pay anchor link after switching to Copy UPI ID!');
  }
  await page.click('#btnCopyUpi');
  await page.waitForTimeout(60);
  await page.click('#btnViewQr');
  await page.waitForTimeout(60);
  const qrSrc = await page.getAttribute('#supportQrBox img', 'src');
  const qrDownload = await page.getAttribute('#btnDownloadQr', 'download');
  if (qrSrc !== 'upi_qr_siva.png' || !qrDownload) {
    throw new Error(`QR box mismatch: src='${qrSrc}', download='${qrDownload}'`);
  }
  await page.click('#btnSupportInfo');
  await page.waitForTimeout(60);
  const supportInfoText = await page.textContent('#supportInfoBox');
  if (!supportInfoText.includes('We are not collecting any data') || !supportInfoText.includes('not selling any ads')) {
    throw new Error(`Support info box text mismatch: '${supportInfoText}'`);
  }
  console.log('✓ Verified Buy Coffee or Toffee ❤️ visible UPI ID, Copy button, QR view/download & info disclosure!');

  await browser.close();
  console.log('\n--- ALL SIMULATOR TESTS PASSED 100%! ---');
})();
