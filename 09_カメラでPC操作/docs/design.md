# 構成・モジュール仕様・開発手順

## v0.2.2 の追加仕様

app/web/browser.mjs は LAB 内の認識結果を処理し、grip.mjs が保持と解除、scenes.mjs が専用 DOM のヒット判定と操作を担当。MediaPipe には入力画素をそのまま渡す。assist.mjs の物理ラベル補正 swap は mirror と独立。LAB の設定は browser キーに保存する。接続内の labEnter で Safety.Lab を立てて既存押下を解放する。labExit または切断まで Ready と frame 入力を拒否し、退出時に許可をリセットする。詳しくは [0.2.2 検証とロードマップ](v022.md) を参照。

風景写真は [Unsplash License](https://unsplash.com/license) の [湖畔](https://images.unsplash.com/photo-1470770841072-f978cf4d019e?w=600&fm=jpg&q=80)、[山岳](https://images.unsplash.com/photo-1464822759023-fed622ff2c3b?w=600&fm=jpg&q=80)、[森林](https://images.unsplash.com/photo-1441974231531-c6227db76b6e?w=600&fm=jpg&q=80) をローカル同梱。実行中の外部取得は行わない。

## v0.2.1 の追加仕様

起動時は RecognitionWindow がメニューを表示し、カメラの開始は待機する。assist.mjs は手の固定、手の形と理由、範囲提案、映像上の位置表示を担当する。easy.mjs は初心者向け画面と練習判定を管理する。設定に hand=Auto と easyVersion を追加。旧版からの初回移行時には手の指定のみ自動選択に変更する。ホスト応答に executions（成功操作の累計）と executed（直近の操作種別）を追加した。詳細と限定検証コマンドは [v0.2.1 の調査結果](v021.md) に記載。

## v0.2.0 の追加仕様

- RecognitionWindow.cs で WebView2 SDK 1.0.4443.33 を使用。Microsoft の LICENSE と NOTICE は配布版 MotionLab 内の WebView2-LICENSE.txt と WebView2-NOTICE.txt。別途 Evergreen Runtime を使用する。ローカルの同一オリジンへの移動のみ許可。カメラは標準許可画面を使い、他の権限は拒否する。許可・停止ボタンは WPF 側に配置し、WebView2 の ProcessFailed、最小化、終了でも停止する。外部ブラウザーは代替経路として維持。
- lab.mjs でプリセット、代表条件、計測、グラフ、JSON 出力を管理。AUTO は成功した片手条件で認識 FPS が最も高いものを選び、同率なら P95 が短い方を選ぶ。速度優先の提案であり精度を保証しない。代表測定は最速の再試行を含む。個別の追加測定は推奨値を上書きしない。
- camera.mjs は同じカメラ条件でストリームを再利用し、手数・推論方式変更時に Worker を切り替える。操作中の通常の補正変更では推論器を再起動しない。ImageBitmap を1フレームに1個作成し所有権を Worker に移す。画素配列の JS コピーを避ける。ブラウザーと WASM 内部のコピー回数は未測定。処理中は最新の時刻だけを保持し古いものを破棄。描画キャンバスはサイズ変更時だけ再確保する。
- 認識が止まった場合の残留を避け、フレーム間の OS 入力補間や予測移動は採用していない。補正は入力サンプル単位。急変・左右の混同・指先または手首の範囲外・競合する押下候補は停止する。ドラッグは開始位置からの相対変位で移動し、クリック確定前の指先のずれを抑える。
- 通信 v1 は維持。設定に profile / count / infer / skeleton / assign / auto を追加し、既知の項目を検査して復元。旧版の設定は CUSTOM として扱う。手数は明示値がない場合1。実操作許可は保存しない。

## 処理の境界

|担当|ファイルと受け渡し|
|---|---|
|ホスト|app/Program.cs の WPF が明示許可・停止・常時監視を担当。app/Host.cs の ASP.NET Core/Kestrel が画面配信、WebSocket、設定ファイルを管理|
|映像入力|app/web/camera.mjs の Camera.open / close が getUserMedia と切断を管理。推論中は最新のフレーム時刻だけ保持|
|推論|tracker.mjs が Worker で ImageBitmap と時刻を受け、最大2手×21点の x,y,z と handedness を返す。CPU 初期値、GPU 選択可|
|認識|engine.mjs の describe が縦横比補正、手首〜中指付け根と掌幅の平均による正規化、関節角度、左右・掌の向き推定を実施|
|割り当て|mapPoint と Mapping.step が枠内座標・候補・確定・押下状態から1イベントを生成。平滑化なし、直近5点平均、EMA、One Euro に対応|
|練習|practice.mjs が同じイベントを仮想カーソルに渡す。成功率は完了ステップ数÷（完了数＋誤操作数）。練習時に操作フレームを送信しない|
|診断・設定|main.mjs が表示、設定範囲検査、状態管理、直近150件のメモリ内ログを担当。映像・ランドマークを記録しない|
|安全・入力|app/Safety.cs の Safety がモード、寿命、座標、頻度、ボタンを管理。IMouse に WindowsMouse または試験用 Mock を注入。PerMonitorV2 と実画面矩形で負座標にも対応|

## ローカル通信 v1

127.0.0.1 の動的ポートだけで待受。Host 一致、WebSocket の Origin 一致、起動時乱数32バイトの16進表記をサブプロトコルに要求。ブラウザーへ URL フラグメントで渡し取得後消去。URL を共有しないこと。同じ PC 上でプロセスやブラウザーを操作できる攻撃者までは保護しない。

/ws 接続時にサーバーから v、session、seq=0、time、monitors、settings を返す。以後は双方独立の連続 seq、接続固有 session、v=1、Unix ミリ秒 time を付ける。UTF-8 JSON の単一テキストフレーム、8192 バイト以内、受信は毎秒85通まで。300 ms 超の遅延、50 ms 超の未来時刻、不正な連番・セッションは切断。未応答が13件に達したら送信を続けず切断する。

|type|データ|
|---|---|
|beat|180 ms 周期。650 ms 途絶で停止|
|frame|frame はブラウザー映像コールバック時刻、score は左右分類の信頼度、monitor は0始まり、action と x,y は下記。220 ms 超の古いデータや逆順を拒否。300 ms 更新なしで停止|
|stop|入力許可を取り消し、押下中なら解放|
|settings|settings は JSON オブジェクトの文字列。停止してローカル保存|

action は idle、abs（0〜1）、rel（−1〜1）、left、right、down、up、vertical、horizontal（y の符号）のみ。応答は echo、active、state、last、ms、inputMs、cpu、mb。許可を与える通信命令は存在しない。移動は17 ms ごと最大85 px、押下間隔140 ms 以上、ホイール間隔65 ms 以上。送信失敗時は停止し、解除失敗時は状態を表示して40 ms 周期で再試行。強制終了・OS 障害時の解放は保証できない。

## ビルドと試験

Windows x64 と .NET 10 SDK で build.cmd を実行。初回復元はネット接続が必要な場合あり。プロジェクト内 .sdk があれば優先。実行時の Web 資産は app/web/vendor に同梱。ソースのない配布版ではビルド不要。

```powershell
node --test tests/engine.test.mjs tests/v02.test.mjs
dotnet run --project tests -c Release
npm.cmd install --prefix .tools --ignore-scripts playwright-core@1.66.1
dotnet run --project tests -c Release -- browser
dotnet run --project tests -c Release -- webview
$env:BENCH='1'
dotnet run --project tests -c Release -- browser
Remove-Item Env:BENCH
dotnet run --project tests -c Release -- demo
.\tests\smoke.ps1
```

最後の試験は発行後に実行。--smoke は開発用に docs/windows.png を更新して閉じる。ブラウザー試験には Edge が必要。demo は開発時にのみ FFmpeg を使用し疑似データの画面を記録する。

## 依存物

- [.NET 10](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) SDK 10.0.405、ランタイム 10.0.16（Core、Windows Desktop、ASP.NET Core）。MIT および第三者告知は配布フォルダーの LICENSE.txt、ThirdPartyNotices.txt を参照。
- [MediaPipe Tasks Vision](https://www.npmjs.com/package/@mediapipe/tasks-vision) 1.5.0 の ESM と WASM。Apache-2.0。web/vendor/LICENSE、NOTICE を同梱。
- [Hand Landmarker](https://ai.google.dev/edge/mediapipe/solutions/vision/hand_landmarker/web_js) の [float16 v1 モデル](https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task)。SHA256 FBC2A30080C3C557093B5DDFC334698132EB341044CCEE322CCF8BCF3607CDE1。MediaPipe の Apache-2.0 文書を同梱。モデル単体の再配布条件は独立に確認できていないため外部配布前に確認すること。
- 開発試験のみ Node.js 25.9.0（MIT）、playwright-core 1.66.1（Apache-2.0）。Edge/Chrome は利用者環境のブラウザーを使用。

## 拡張とロードマップ

v0.2 系で手の向きや個人差の判定改善と実機計測、v0.3 以降に姿勢・キーボード、顔、独自ジェスチャー、ゲーム・3D、iPhone、センサー、複数入力を順次検討する。

将来は Camera の出力を映像にする経路と、認識済み landmarks と時刻を describe に渡す経路を比較する。iPhone 内推論と PC 推論は通信量・発熱・遅延・精度・プライバシーで評価する。姿勢、顔、加速度、ジャイロ、音声には独立したメッセージ型を設ける。OS 入力、アプリへの直接配信、仮想ゲームパッドは別の出力先として設計する。現版は LAN、ペアリング、外部アプリ専用連携を実装しない。
