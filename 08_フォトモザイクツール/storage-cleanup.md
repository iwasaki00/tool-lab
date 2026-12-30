# v1.1.2 保存容量の整理

対象はこのプロジェクト配下の通常ファイル。サイズは論理容量。ゴミ箱を空にしていないため、ドライブ空き容量の増加を示す数値ではありません。集計時点以後の記録自身の書込みは含みません。

|項目|整理前|整理後|
|---|---:|---:|
|総バイト|10047428342|7022042483|
|ファイル数|192715|137204|
|animals MiB|433.01|71.91|
|video MiB|2047.74|1498.29|
|images MiB|4396.13|2757.27|
|labImages MiB|3423.49|2380.79|
|web MiB|513.30|511.18|
|cache MiB|988.44|319.36|
|build MiB|1804.41|966.55|

差引 2885.23 MiB 削減（30.11%）。動物写真 1726 → 270 枚。画像・動画やキャッシュ・Web・ビルドは拡張子とパスで分類し、区分は重複。labImages は素材写真を除く lab・artifacts・evidence 内の画像概算。

## ゴミ箱へ移したもの

Windows Shellのリサイクル指定を使用。最初の呼出しはCOMの型不一致で処理開始前に停止。型を修正して再実行し最初の項目でゴミ箱の元フォルダを確認。結果は移動後の元パスの有無で判定。対象ディレクトリは1行に集約して中のファイル数と容量を記録。完全削除への切替なし。移動未完了 0 件。

|分類・理由|ファイル数|MiB|
|---|---:|---:|
|B|1456|361.10|
|C|61149|2922.47|
|trial build|187|305.21|
|old thumbnails|26000|669.07|
|same SHA256 as evidence|11|549.45|
|output test|3|341.52|
|verified development photo|1456|361.10|
|v112 test output|32|140.73|
|cancellation trial|1|11.85|
|test extraction identical to preserved ZIP|14016|362.80|
|old extraction identical to preserved ZIP|20899|541.85|

## 保持方針

A　ソース・依存ファイル・設定・操作資料・検証記録・ユーザーデータ・出典と正式配布物を保護。大きな要因は旧バンクの大量サムネイル、検証動画の複製、検証ビルドと展開コピー。

B　開発用取得写真1,726枚のうち既存目録の1,000枚から目標100枚と比較室の参照を優先し、分類、RGB区分、縦横比、短辺長を考慮して270枚を選定。野生32、鳥32、海31、猫30、犬29、昆虫31、小動物29、爬虫類等29、その他27。取得記録と全ファイルのSHA-256を移動前に照合、残存270枚は移動後にも照合。過去の目録は manifest-1000.json / csv として保存。旧画像はゴミ箱で元の場所へ戻せます。追加取得なし。

C　試験用ビルド、生成済みサムネイル、保存版とのハッシュ一致動画、巨大画像試験出力、ZIPと全ファイルが一致する展開コピーを対象とした。生成済み比較シートと拡大例のみ残し、今回の試験動画は作成していない。

D　下記は旧データ参照、出典・再現性、ユーザー所有の可能性を考慮して保留した領域。開発PC外や他プロジェクト、ユーザーのローカルアプリ設定は整理対象外。旧SQLiteの写真パスは取得当時の記録であり、現行版は270枚の別バンクを自動構築する。

- lab/v4-photos　480.80 MiB
- lab/v5　625.51 MiB
- lab/v7　524.86 MiB
- lab/v8　737.72 MiB
- lab/animal-world　359.29 MiB
- artifacts/animal-world　530.27 MiB
- lab/rt11　190.34 MiB
- evidence/v0.8　561.83 MiB

正式ZIPは全て保持。1.1.1と1.1.2以前の旧版も削除していません。

- dist/PhotoMosaicLab-0.1.0-win-x64.zip　0.03 MiB
- dist/PhotoMosaicLab-0.2.0-win-x64.zip　2.28 MiB
- dist/PhotoMosaicLab-0.3.0-win-x64.zip　28.49 MiB
- dist/PhotoMosaicLab-0.4.0-win-x64.zip　28.63 MiB
- dist/PhotoMosaicLab-0.5.0-win-x64.zip　53.68 MiB
- dist/PhotoMosaicLab-0.6.0-win-x64.zip　53.73 MiB
- dist/PhotoMosaicLab-0.7.0-win-x64.zip　53.78 MiB
- dist/PhotoMosaicLab-0.8.0-win-x64.zip　53.83 MiB
- dist/PhotoMosaicLab-0.9.0-win-x64.zip　53.95 MiB
- dist/PhotoMosaicLab-1.0.0-win-x64.zip　53.96 MiB
- dist/PhotoMosaicLab-1.1.0-win-x64.zip　54.00 MiB
- dist/PhotoMosaicLab-1.1.1-win-x64.zip　54.00 MiB
- dist/PhotoMosaicLab-1.1.2-win-x64.zip　54.01 MiB

今後は「開発フォルダ容量確認.cmd」で点検。重複調査は1 MiB以上の同サイズファイルをSHA-256で照合。docs/git-storage.md を参照。
