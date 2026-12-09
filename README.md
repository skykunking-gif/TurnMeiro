# TurnMeiro（回転迷宮）

部屋ごと回して玉をゴールへ導く、3D の空間認識パズルゲームです。
玉は直接動かせません。ステージ全体を傾け・回転させて重力の向きを変え、トゲや風車などのトラップを避けながら進みます。

- エンジン：Unity 6.3（6000.3.17f1）/ URP / 新 Input System
- 対応：PC（キーボード・マウス）、スマホ（スワイプ・傾きセンサー）

## 遊び方

1. Unity Hub でこのフォルダを開く（Unity 6000.3.17f1）
2. `Assets/Scenes/TurnMeiro.unity` を開いて再生する
3. タイトル画面でステージを選ぶ（数字キー 1〜8 でも開始可）

### 操作

| | PC | スマホ |
|---|---|---|
| 部屋を傾ける | 左ドラッグ / WASD・矢印キー | スワイプ |
| 回転 | Q・E / ホイール / 右ドラッグ | 2本指でひねる |
| ズーム | Z・X / Ctrl＋ホイール | ピンチ |
| ゆっくり操作 | Shift を押しながら | — |
| 90°ずつ回すモード | Tab | 画面のボタン |
| 視点切替（正面／斜め45°／クォーター） | V | 「視点」ボタン |
| やり直し | R | — |
| ポーズ | Esc / P | — |
| 本体の傾きで操作 | — | 「傾き」ボタン（センサーがある端末のみ） |

## ステージ

| # | ステージ | 内容 | ★3の目標タイム |
|---|---|---|---|
| 1 | はじめの一歩 | 基本操作。全部に壁がある | 40秒 |
| 2 | 坂道とカーブ | 上り下りとカーブ。少しだけ壁のない床 | 50秒 |
| 3 | らせん階段 | いろいろな形の通路 | 70秒 |
| 4 | トゲの小道 | 障害物の入門。トゲ・バンパー・押し出しブロック | 70秒 |
| 5 | トゲと風車 | 風車・分かれ道・押し出しブロック・赤いバー | 90秒 |
| 6 | 垂直迷宮 | 壁をのぼる・段差から落ちる・ループ | 110秒 |
| 7 | ねじれ回廊 | ねじれた筒、段差から落ちる、ループ | 120秒 |
| 8 | 迷宮の核心 | 総まとめ | 160秒 |

ベストタイムと星は端末に保存されます（PlayerPrefs）。

## unityroom に公開する

1. Unity のメニュー **TurnMeiro → unityroom 用 WebGL ビルド** を実行する
   （unityroom 向けの設定（Gzip 圧縮、Decompression Fallback オフ）は自動で入る）
2. `Builds/WebGL/Build/` にできる4つのファイルを、[unityroom](https://unityroom.com/) のゲーム編集ページでアップロードする
   - `WebGL.loader.js`
   - `WebGL.data.gz`
   - `WebGL.framework.js.gz`
   - `WebGL.wasm.gz`
3. 画面サイズは 16:9（例：960×540）がおすすめ。UI は画面サイズに合わせて伸び縮みする

コマンドラインからビルドする場合（Unity を閉じた状態で）：

```sh
Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod TurnMeiro.EditorTools.WebGLBuild.BuildCI
```

### 日本語フォントについて

ブラウザ版では PC のフォントを使えないため、[Noto Sans JP](https://fonts.google.com/noto/specimen/Noto+Sans+JP)（SIL Open Font License）を同梱しています（`Assets/TurnMeiro/Resources/Fonts/`）。
サイズを小さくするため、ゲームのスクリプトに出てくる文字とかな・英数字だけに絞ってあります。**新しい漢字を UI に使ったら**、元のフォントをダウンロードして作り直してください（Python と `pip install fonttools` が必要）：

```sh
python Tools/make_font_subset.py "NotoSansJP[wght].ttf" Assets/TurnMeiro/Scripts Assets/TurnMeiro/Resources/Fonts/NotoSansJP-Medium.ttf
```

## しくみ

- **部屋の回転**：実際にはステージは動かさず、カメラと重力をまとめて回しています。重力は常に「画面の下」向きです。こうすると、速く回しても玉が壁をすり抜けません。
- **すべてコードで生成**：コース・UI・効果音はスクリプトが作ります。シーンには `GameManager` を1つ置くだけです。外部のモデルや音声ファイルは使っていません。

## フォルダ構成

```
Assets/
  Scenes/TurnMeiro.unity     ゲーム本体のシーン
  TurnMeiro/
    Materials/               ベースのマテリアル（色はコードで複製して変える）
    Resources/Fonts/         同梱の日本語フォント（WebGL 用）
    Editor/WebGLBuild.cs     unityroom 向け WebGL ビルド
    Scripts/
      GameManager.cs         進行・UI・ステージ生成
      StageView.cs           部屋の回転（カメラと重力）と入力
      Levels.cs              8ステージのコース定義
      Track.cs               コース（通路）の組み立てと重なりチェック
      Ball.cs                玉
      Components.cs          トゲ・バンパー・風車・押し出しブロック・チェックポイント・ゴール
      MeshUtil.cs            メッシュ生成ユーティリティ
      UIKit.cs               UI 生成ユーティリティ
      Sfx.cs                 効果音の合成
Tools/
  validate_levels.py         Unity なしでコースの重なりをチェック
  make_font_subset.py        日本語フォントを使う文字だけに絞る
作業ログ.md                   変更の記録
```

## コースのチェック（Unity 不要）

`Levels.cs` を編集したら、コース同士が重なっていないか次のコマンドで確認できます。ゲーム内の `TrackBuilder.Validate` と同じチェックです。

```sh
python Tools/validate_levels.py Assets/TurnMeiro/Scripts/Levels.cs
```
