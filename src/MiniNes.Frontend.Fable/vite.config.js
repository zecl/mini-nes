import { defineConfig } from "vite";
import { readFileSync } from "node:fs";
import { resolve, dirname } from "node:path";
import { fileURLToPath } from "node:url";

const here = dirname(fileURLToPath(import.meta.url));

// 本文を content/<lang>/body.md から index.html へ差し込む。
// ロケールごとにディレクトリを分けるのは、md-translate の --input が
// ディレクトリ単位だから（同じ階層に置くと ja と en の両方を入力に食う）。
// HTML のまま置くのは、md-translate が生 HTML ブロックの中身を訳せるため
// （Markdown へ書き直すと記法の変換が 1 段増える）。
//
// **content の行頭にインデントを付けないこと。** 4 スペース以上あると Markdown が
// インデントコードブロックとして食い、翻訳ユニットが 1 件も出ない。ファイル自体は
// 壊れないので、英語版が日本語のまま出るまで気づけない
//
// ★lang 属性も一緒に差し替える。App.fs はここを読んで画面の字を選ぶ（module L）。
//   置き忘れると **静的な字だけ英語で、押した瞬間に日本語** になる。
//   body.md を数える検査は緑のままなので、焼いて押すまで気づけない。
//   2026-08-25 まで実際にその状態だった（元のエミュレータ側の同じ直しで見つかった）。
//
// ★差し込み先が消えていたら落とす。黙って素通りすると、本文の無い（または
//   日本語のままの）ページがそのまま焼き上がる。**vite も fable も検査も通る。**
const contentPlugin = (lang) => ({
  name: "minines-content",
  transformIndexHtml(html) {
    const body = readFileSync(resolve(here, "content", lang, "body.md"), "utf8").trimEnd();

    if (!html.includes("<!--content-->")) {
      throw new Error("index.html に <!--content--> が無い。本文の差し込み先が消えている");
    }
    if (!html.includes('<html lang="ja">')) {
      throw new Error('index.html に <html lang="ja"> が無い。lang の差し替え先が消えている');
    }

    return html.replace('<html lang="ja">', `<html lang="${lang}">`).replace("<!--content-->", body);
  },
});

// --mode en で英語版を出す。環境変数を使わないのは、cross-env のような依存を
// 増やさずに Windows でも同じコマンドで動かすため
export default defineConfig(({ mode }) => {
  const lang = mode === "en" ? "en" : "ja";

  return {
    root: ".",
    base: "./",
    build: { outDir: lang === "en" ? "dist-en" : "dist" },
    publicDir: "public",
    plugins: [contentPlugin(lang)],
  };
});
