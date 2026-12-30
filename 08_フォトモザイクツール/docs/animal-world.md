# ANIMAL WORLD　実写真デモ

v1.1.2 の現行目録は metadata/manifest.json と manifest.csv（270枚）。旧出典は manifest-1000.json と manifest-1000.csv。写真図鑑は現行版、比較結果と独立したWeb世界は過去の記録です。旧版用の再生成スクリプトは1,000枚が前提です。写真の自動取得はしません。以下は過去の PHOTO MOSAIC LAB v1.0.0 のローカル鑑賞用です。起動ファイルはプロジェクト直下にあります。

|ダブルクリック|動作|
|---|---|
|動物の世界を鑑賞.cmd|PC内のHTTPサーバーとブラウザを起動。サーバーのウィンドウを閉じると終了|
|動物写真一覧.cmd|カテゴリーや平均色を選んで絞り込み。投稿者リンクのみ外部サイト|
|動物モザイク比較.cmd|分割数、補正、使用素材数、誤差と生成時間を比較。画像クリックで拡大し、もう一度クリックで原寸に切替|
|動物サンプル作成.cmd|開発用。選定済みのローカル写真と目録、目標IDがある場合に生成。既存のWeb出力があれば保護して終了|

## 見どころ

ライオンから始まります。詳細設定の探索経路で NO REPEAT を選び、自己参照を0%にして、まずは速度1倍で AUTO JOURNEY を開始してください。全体像を長く見るには速度を下げます。鑑賞ボタンでパネルを隠せます。手動では見たい写真にポインターを置いてホイールで拡大し、逆回転で戻ります。100作品の目標に選んだ写真だけに次の階層があります。他のタイルは単体写真の細部を楽しめます。

- INFINITE FLIGHT は次の作品へ連続して飛び込む動きです。
- DREAM はゆったり漂います。酔いやすい場合は回転を切ってください。
- CINEMA PRO は全体の見渡しと拡大を組み合わせます。
- DISCOVERY は未訪問の作品を優先し、COMPLETE TOUR は全作品の訪問を目指す経路指定です。

## 写真と出典

[写真データセット](https://registry.opendata.aws/inaturalist-open-data/) と [利用条件の案内](https://help.inaturalist.org/en/support/solutions/articles/151000169918-can-i-use-the-photos-and-sounds-that-are-posted-on-inaturalist-) を参照し、写真自体の license_code が cc0 のファイルに限定。投稿者と撮影者の同一性や第三者の権利まで保証できません。外部公開前に各出典を再確認してください。個人素材の許可は変更しません。

- lab/animal-world/metadata/ に manifest.json、manifest.csv、CREDITS.txt、licenses.md。title は原題がないため学名と写真IDを組み合わせた識別名。author は投稿者表示名です。元寸法はAPI記録値。取得した large 版を回転補正・縮小・JPEG保存。位置情報は保存画像から除外しています。
- artifacts/animal-world/reports/works.csv に作品IDと出典を記録。web/ の各作品JSONの layout.Cells[].MaterialId または mosaics/ の各配置JSONの Cells[].MaterialId を manifest.json の sha256 で引くと各タイルの出典が分かります。写真一覧から除外した過去の試作素材は metadata/excluded-番号.json に保持しています。
- 動画は同じ世界の完成画像とビューアーの記録。タイトル順に目標リストの1、1、7、8、5番から開始。reports/viewer.json に自動鑑賞の訪問記録を保存します。
- lab/ と artifacts/ はGit対象外です。新規取得したリポジトリに写真・動画・Web世界はありません。配布ZIPの内容は従来のままです。

## 再取得と選定

プロジェクト直下で Python 3.10 以上と requests、Pillow、numpy を使用します。常駐プロセスはありません。既存の選定結果を保つため、別テーマややり直しには settings.json をコピーし、destination に lab/ 配下の新しいフォルダを指定します。theme、カテゴリーごとの枚数と検索語（縦線区切り）、iconic、keywords、count、maxSize、通信間隔、再試行回数を設定します。許容条件は CC0 のみ。生存注釈での補充例は refill.json、飼育動物優先の補充例は polish.json です。検索結果は変動するため同じIDが揃う保証はありません。

```powershell
python animal/collect.py 30 animal/settings.json
python animal/collect.py 100 animal/settings.json
python animal/collect.py 500 animal/settings.json
python animal/collect.py 1000 animal/settings.json
```

各段階で previews/ の縮小一覧を確認し、除外する写真番号を保存先の exclude.txt に空白区切りで記入して同じコマンドを再実行します。Ctrl+Cで中断。既存のSHA-256を検証し、再取得を省略します。識別番号、SHA-256、縮小輝度の差分ハッシュで重複を抑制します。ログは logs/events.jsonl。公開APIは直列、画像は間隔を空けて最大4件、429・503では待機し、アクセス拒否時は停止します。失敗した場合も取得元の制限を回避しないでください。

Wikimedia Commons 用の commons.example.json は未実地検証です。公開してよい実在の連絡先メールまたは https のURLを環境変数 COMMONS_CONTACT に設定し、APIの検索語または Category: から始まるカテゴリーを指定します。画像も直列取得です。[API作法](https://www.mediawiki.org/wiki/API:Etiquette) と [利用制限](https://www.mediawiki.org/wiki/Wikimedia_APIs/Rate_limits) を確認してください。今回は公開連絡先を設定せず、この取得元にはアクセスしていません。

## 開発時の再生成

動物デモの生成先は固定です。targets.txt は採用目録内の写真番号を1行1点、計100行で指定します。先頭10件は比較室に表示する動物順です。専用バンクでのみ選定写真を許可します。選外ファイルは保存しますが生成には使用しません。新しいPCでPythonを自動検出できない場合は PHOTO_PYTHON に実行ファイルを指定してください。animal/compile.ps1 は専用の補助EXEを lab/ に作成します。

- animal/gallery.py は一覧・比較室、animal/check.py は全リンク・ハッシュ・EXIF検査を担当。
- node animal/test-gallery.cjs はローカルHTML、node animal/watch.cjs は実世界での代表操作を検査。Playwright・Chromiumが必要です。動画記録は --record を付け、外部FFmpegで短尺1本にまとめます。録画済みMP4には上書きしません。

## v1.0.1 の改善候補

1. 起動時は簡易版を開き、単体作成と無限モザイク作成を分ける。テーマ別の写真サンプルとワンクリックデモを並べる。
2. エクスプローラー形式のフォルダ選択、パス直接入力と貼り付け、前回フォルダの記憶を加える。主要ボタンを強調し、完了通知に次の操作を表示する。
3. Web出力後にブラウザから開けるようにする。許可操作の簡略化は選定済みサンプルのみに限定する。
4. 鑑賞モードを日本語で説明する。階層移行時の縦横比変化、拡大速度と全景保持時間を調整し、自己参照と同種の連続表示を抑える。移行できる写真を手動鑑賞時に識別しやすくする。
5. PHOTO COLLECTOR のGUI組み込みを検討する。候補の確認・除外と補充、ライセンスと撮影者の確認、途中再開を一連の画面で行えるようにする。

本体への採用はユーザーの鑑賞後に判断します。
