#!/usr/bin/env node
// デモ本文（content/{ja,en}/body.md）の ja / en がズレていないかを検査する。
//
// 使い方:
//   node scripts/check-demo-content.mjs
//
// 見るもの:
//   1. 行数が一致するか          … ja に足して en に足し忘れた
//   2. 構造の指紋が一致するか    … 配線が壊れた（id が変わるとデモが動かない）
//   3. en に日本語が無いか       … 訳し忘れた
//   4. App.fs の日本語が L.pick を通っているか … 押した瞬間だけ日本語が出る
//   5. lang の差し替えが両端そろっているか      … 通していても ja が出る
//
// 4 と 5 を足した理由:
//   **body.md を全部英語にしても、英語版は押した瞬間に日本語を出していた。**
//   1〜3 は body.md しか見ないので、そのあいだずっと緑だった。
//   穴は 2 つ重なっていて、どちらか片方だけ直しても直らない。
//     - App.fs に文字列表が無い（日本語が直に書いてある）
//     - vite が <html lang> を書き換えないので、表があっても ja を選ぶ
//
// 見ていないもの:
//   訳の質。ja を書き換えて en が古いまま（構造が変わらない書き換え）。
//   22 行なので、そこは目視で足りる。
//   ex.Message（localStorage / atob がブラウザの言語で出す字）。訳しようがない。
//   SaveState.fs の Error は SaveError の DU になったので、ここは見なくてよくなった
//   —— ケースを足して App.fs を直し忘れると FS0025 でビルドが止まる。
//
// なぜ md-translate を持ってこないか:
//   body.md は生 HTML で 22 行、訳す文字列は 10 個程度。md-translate は
//   Markdown を訳す道具で、生 HTML は rawHtml として保護される側にある。
//   基盤を持ち込むコストが釣り合わない。

import fs from 'node:fs';

const JA = 'src/MiniNes.Frontend.Fable/content/ja/body.md';
const EN = 'src/MiniNes.Frontend.Fable/content/en/body.md';

// ひらがな / カタカナ / 漢字
const JP = /[\u3040-\u309f\u30a0-\u30ff\u4e00-\u9fff]/;

/**
 * 構造の指紋。タグ名・id・class だけを順番に拾う。
 * 訳文は入らないので ja と en で一致するはず。
 */
function fingerprint(text) {
  return text.match(/<[a-z][a-z0-9]*|id="[^"]*"|class="[^"]*"/g) ?? [];
}

function read(path) {
  if (!fs.existsSync(path)) {
    console.error(`ファイルがありません: ${path}`);
    console.error('  **1 行も見ていません**。パスの取り違えか、リポジトリルート以外から呼んでいます。');
    process.exit(1);
  }
  return fs.readFileSync(path, 'utf8');
}

const jaText = read(JA);
const enText = read(EN);

const jaLines = jaText.split(/\r?\n/);
const enLines = enText.split(/\r?\n/);
const jaFp = fingerprint(jaText);
const enFp = fingerprint(enText);
const jaJp = jaLines.filter((l) => JP.test(l)).length;
const enJpLines = enLines
  .map((l, i) => [i + 1, l])
  .filter(([, l]) => JP.test(l));

console.log(
  `ja_lines=${jaLines.length} en_lines=${enLines.length} ` +
    `ja_tags=${jaFp.length} en_tags=${enFp.length} ` +
    `ja_jp=${jaJp} en_jp=${enJpLines.length}`,
);

let rc = 0;

// ── 陽性対照 ────────────────────────────────────────────
// 「0 件だから緑」を作らない。1 つも拾えていない状態を緑にしない。

if (jaLines.length < 2) {
  console.error('ja が空です。');
  console.error('  **陽性対照**: ファイルが読めていない状態で「一致」と言わないため。');
  rc = 1;
}

if (jaFp.length < 1) {
  console.error('構造の指紋が 1 つも取れていません。');
  console.error('  **陽性対照**: 指紋のパースが壊れると「ja と en が一致」は常に真になります。');
  rc = 1;
}

if (jaJp < 1) {
  console.error('ja に日本語が 1 文字もありません。');
  console.error('  **陽性対照**: 日本語の検出そのものが効いているかの確認です。');
  console.error('  ここが 0 のとき、下の「en に日本語なし」は【全部見て 0】ではなく');
  console.error('  【1 つも拾えず 0】かもしれません。');
  rc = 1;
}

// ── 本検算 ──────────────────────────────────────────────

if (jaLines.length !== enLines.length) {
  console.error(`行数が違います（ja=${jaLines.length} en=${enLines.length}）。`);
  console.error('  片方に足して、もう片方に足し忘れています。');
  rc = 1;
}

if (jaFp.length !== enFp.length || jaFp.some((v, i) => v !== enFp[i])) {
  console.error('構造の指紋が一致しません（タグ名 / id / class の並び）。');
  const n = Math.max(jaFp.length, enFp.length);
  for (let i = 0; i < n; i++) {
    if (jaFp[i] !== enFp[i]) {
      console.error(`  #${i}  ja: ${jaFp[i] ?? '(無し)'}  /  en: ${enFp[i] ?? '(無し)'}`);
    }
  }
  console.error('  id や class がズレると CSS と JS が当たらなくなります');
  console.error('  （<canvas id="screen"> の id が変わるとデモが動きません）。');
  rc = 1;
}

if (enJpLines.length > 0) {
  console.error(`en に日本語が残っています（${enJpLines.length} 行）。`);
  for (const [n, l] of enJpLines) {
    console.error(`  L${n}: ${l.trim()}`);
  }
  console.error('  訳し忘れです。ja を直したら en も直してください（訳す文字列は 10 個程度）。');
  rc = 1;
}

// ── 押した瞬間に出る字（App.fs）────────────────────────
//
// body.md は静的な字しか持っていない。ボタンを押したあとに出る字は App.fs 側にある。
// **ここを見ないと、body.md が全部英語でも英語版は日本語を出す。**
//
// 判定は「その日本語リテラルの手前（直前の空行まで）に L.pick があるか」。
// 1 行に収まらない L.pick も同じ段落に入るので拾える。

const APP = 'src/MiniNes.Frontend.Fable/App.fs';
const INDEX = 'src/MiniNes.Frontend.Fable/index.html';
const VITE = 'src/MiniNes.Frontend.Fable/vite.config.js';

const appSrcRaw = read(APP);

// 行コメント（// と ///）を落とす。コメントの中の日本語は画面に出ない。
// **落とさないと、この検査の説明文そのものが赤くなる。**
const appSrc = appSrcRaw.replace(/^[ \t]*\/\/.*$/gm, '');

// 三重引用（"""..."""）は生の JS。中では L.pick を通せないので、
// **日本語が 1 文字でもあれば落とす**（外から $0 で渡す形にする）。
const triples = [...appSrc.matchAll(/"""[\s\S]*?"""/g)];
for (const t of triples) {
  if (JP.test(t[0])) {
    const line = appSrc.slice(0, t.index).split('\n').length;
    console.error(`App.fs:${line} の """ ブロック（生の JS）に日本語があります。`);
    console.error('  中では L.pick を通せません。F# 側で選んで $0 で渡してください。');
    console.error('  **ここは JS 文字列の中なので、リテラルを数える検査からも隠れます。**');
    rc = 1;
  }
}

// 三重引用を伏せてから、普通の文字列リテラルを拾う
const appMasked = appSrc.replace(/"""[\s\S]*?"""/g, (m) => ' '.repeat(m.length));
const jpLits = [...appMasked.matchAll(/"(?:[^"\\]|\\.)*"/g)].filter((m) => JP.test(m[0]));

// ── 陽性対照 ────────────────────────────────────────────
if (jpLits.length < 1) {
  console.error('App.fs から日本語リテラルが 1 つも取れていません。');
  console.error('  **陽性対照**: 正規表現かファイルの形が変わると、下の L.pick 検査は');
  console.error('  【全部通っている】ではなく【1 つも見ていない】で緑になります。');
  rc = 1;
}

// 日本語リテラルの **直前** が L.pick の第 1 引数の位置か。
//
// ★「同じ段落のどこかに L.pick があるか」では通らない。
//   2026-08-25 に、この検査を書いた本人が壊し検査で踏んだ:
//
//     | None -> status (L.pick "ロード失敗: ROM がありません" "Load failed: ...")
//     | Some m ->
//         ...
//         | null -> status "セーブデータがありません"        ← 通し忘れ
//
//   同じ関数の中に別の L.pick があるので、段落で見ると **緑になる。**
//   関数が長いほど当たらなくなる。位置で見ること。
//
// ★この形で足りているのは、**mini-nes の 13 件がどれも `L.pick "…"` か
//   `L.pick (sprintf "…"` だから。** `L.pick (if x then "ja" else "ja2") …` のような
//   形が増えると、**通っているのに赤くなる**（黙って通す側ではないので気づける）。
//   そのときは、L.pick の後ろを 2 つぶん読んで
//   ja 側 / en 側の**範囲**を出す形に直す。
//
//   en 側に日本語を書いてしまった場合も、この形なら赤くなる（直前が L.pick でないため）。
const PICKED = /L\.pick\s*(\(\s*sprintf\s+)?$/;

for (const m of jpLits) {
  if (!PICKED.test(appMasked.slice(0, m.index))) {
    const line = appMasked.slice(0, m.index).split('\n').length;
    console.error(`App.fs:${line} の ${m[0].slice(0, 40)} が L.pick の ja 側に居ません。`);
    console.error('  **英語版でも、この日本語がそのまま画面に出ます。**');
    console.error('  形は `L.pick "ja" "en"` か `L.pick (sprintf "ja" x) (sprintf "en" x)`。');
    rc = 1;
  }
}

// ── lang の差し替え（両端）──────────────────────────────
//
// L.pick は document.documentElement.lang を見る。**片端でも欠けると常に ja。**
// index.html 側は差し替え先、vite.config.js 側は差し替える手。

const indexSrc = read(INDEX);
const viteSrc = read(VITE);

if (!indexSrc.includes('<html lang="ja">')) {
  console.error('index.html に <html lang="ja"> がありません。');
  console.error('  vite の差し替え先です。形が変わると en 版も lang="ja" のまま焼けます。');
  rc = 1;
}

if (!viteSrc.includes('<html lang="ja">') || !viteSrc.includes('lang="${lang}"')) {
  console.error('vite.config.js が <html lang> を差し替えていません。');
  console.error('  App.fs の L.pick はここを読んで字を選びます。差し替えないと');
  console.error('  **静的な字だけ英語で、押した瞬間に日本語**になります。');
  rc = 1;
}

if (rc === 0) {
  console.log('OK: ja と en は行数・構造とも一致し、en に訳し忘れはありません。');
  console.log(`  App.fs の日本語リテラル ${jpLits.length} 件はすべて L.pick を通っています。`);
  console.log(`  """ ブロック ${triples.length} 件に日本語なし。lang の差し替えは両端そろっています。`);
  console.log('  このゲートが **見ていないもの**:');
  console.log('    訳の質');
  console.log('    ja を書き換えて en が古いまま（構造が変わらない書き換え）');
  console.log('       → 22 行なので目視で足ります');
  console.log('    ex.Message（localStorage / atob がブラウザの言語で出す字）');
  console.log('       → 訳しようがないので、英語版でもそこだけ元の言語で出ます');
}

process.exit(rc);
