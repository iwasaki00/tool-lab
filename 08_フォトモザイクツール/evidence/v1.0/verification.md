# 1.0.0 最終照合記録

[判定と旧版互換性](../../PROJECT_COMPLETION_v1.0.0.md) ・ [機能別の証跡](../../docs/audit10.md) ・ [実機受入](../../docs/iphone.md)

## 最終配布物

- Windows x64 Release、PhotoMosaicLab-1.0.0-win-x64.zip、56,583,722 bytes。SHA-256 は 49B8E8745EBDA41F260560558A86E6A9DFEB60CF716AD5708F01E376C35DF2D9。
- 同じPCで新規の日本語・空白入りフォルダに展開。起動.cmd からフォームの FINAL MASTERPIECE、v1.0.0、応答、閉じる操作による終了を確認。ファイル版 1.0.0.0。QRCoder、Magick.NET Core・Q8・Native、許諾文あり。FFmpeg、ffprobe、動画なし。
- 展開EXEの PhotoBank に人工画像を登録、閉じて再度開き9件を取得。BMP、GIF、JPG、PNG、TIFF、WebP、ICO、HEIC、AVIF。初回試験はPowerShellの呼出しで対象指定が空文字になり0件。反射呼出しで null を保持し全件検索を確認。
- 展開版 --simple-test で人工素材から10作品を作成。Web出力 6,245,553 bytes、照合160件、不一致・欠落0。PC内通信8件成功・5件拒否、QR生成。別端末からの通信は未確認。
- Webビューアー起動.cmd --check でループバックHTTPから manifest.json を取得し13作品と正常終了を確認。最初の試験クライアントの文字化けはUTF-8指定で解消。通常起動での既定ブラウザ自動呼出しは未試験。
- tests/final-release.cjs で同梱5世界のチェックサムに記載されたファイルとビューアーの一致を確認。Chromiumで5世界と旧web10に現行ビューアーを適用した世界がそれぞれ深度2に到達。photo13で詳細256px、逆ズーム成功。
- tests/final-privacy.cjs で同梱JSON 274、JPEG 3,116、別途生成した4作品のJSON 8、JPEG 61を検査。指定したローカルパス、GPS・EXIFキー、JPEGのEXIF・XMP署名の検出0。起動スクリプト・Webコードで開発者パスの指定パターン検出0。自由記述や画像内容の審査は含まない。

## 変更箇所の試験

- [C#試験ログ](core.txt) は試験用ビルドの src/FinalCheck.cs。復元失敗を修正後、再試験に合格。故障試験は隔離先だけで実施。
- tests/final-web.cjs chromium webkit で両方成功。旧版からの再開、記録復元と容量エラー時のロールバック、発見・ヒント・時間切れ、世界変更、D、移動・ズーム・戻る・鑑賞を確認。WebKitのホイールはイベント注入。iPhoneのピンチ性能は対象外。
- tests/final-camera.cjs の[照合値](camera.txt)。作品不一致0、正規化座標の最大誤差は約1.12×10⁻¹⁶、倍率約3.56×10⁻¹⁵、回転0。外部FFmpegでNVENCが使用できずCPUでH.264、960×540、30fps、150フレーム、AAC付き5秒を出力。フレームレートの情報から視覚品質は判定しない。

## Gitと既存データ

- 作業前の画像134,832件、動画164件、配布ZIP 9件について対象拡張子のパス、サイズ、更新日時の集計ハッシュが一致。除外済み65動画も個別照合。旧ZIP 9件の各SHA-256も一致。全原画のバイト比較は行っていない。
- 隔離した試験用リポジトリで変更50 MiBの警告、未追跡100 MiBとステージ済み100 MiBの停止を確認。実プロジェクトはステージ操作なし。既存の除外規則・サイズ検査を維持。
- 変更対象は src/BankWindow.cs、src/Cinema.cs、src/Core.cs、src/Discovery.cs、src/Main.cs、src/Vault7.cs、viewer/discovery.js、viewer/index.html、build.ps1、verify.ps1、両起動cmd、README.md、docs/iphone.md。追加は src/FinalCheck.cs、上記4本のcjs、CHANGELOG.md、PROJECT_COMPLETION_v1.0.0.md、docs/audit10.md、docs/licenses.md、evidence/v1.0/。配布物と試験用データはGit除外。
