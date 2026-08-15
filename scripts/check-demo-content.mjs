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
//
// 見ていないもの:
//   訳の質。ja を書き換えて en が古いまま（構造が変わらない書き換え）。
//   22 行なので、そこは目視で足りる。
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

if (rc === 0) {
  console.log('OK: ja と en は行数・構造とも一致し、en に訳し忘れはありません。');
  console.log('  このゲートが **見ていないもの**:');
  console.log('    訳の質');
  console.log('    ja を書き換えて en が古いまま（構造が変わらない書き換え）');
  console.log('       → 22 行なので目視で足ります');
}

process.exit(rc);
