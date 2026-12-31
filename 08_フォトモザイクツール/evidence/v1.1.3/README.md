# PHOTO MOSAIC LAB v1.1.3 — FINAL RELEASE

2026-12-31　Windows x64 ローカル限定検証

- Release ビルド成功。既存の CS0649 警告12件。ファイル版・製品版ともに 1.1.3.0。
- PhotoMosaicLab-1.1.3-win-x64.zip は 56,736,839 バイト。SHA-256 は 9f1b0f6f932b2b509687d6d16753f3af8fff5a1e482874286910fc52cdc67a94。
- ZIPのCRCと「配布 確認」に展開した3,506ファイルの内容を確認。動物写真本体の同梱なし。直下と展開先の起動.cmd から起動し、応答・終了を確認。
- ICO の透過と7サイズを復号。EXE の RT_GROUP_ICON 32512 と全 RT_ICON の内容を照合。シェル大小とエクスプローラー、タイトルバー、タスクバーで確認。WM_GETICON の大小は通常起動と展開起動で一致。Alt＋Tab は前面化できず未確認。対象内に既存ショートカットなし。
- 同じソースの Release コンパイルで既存270枚から1,040タイル生成、自動鑑賞で次階層へ移行、ビューアー終了、親画面からPNG保存処理、640×848px再読込、終了を確認。保存ダイアログ操作なし。長時間・大規模・Web・別PC試験なし。
- 旧ZIP13本のハッシュは不変。旧展開版3,505ファイルと旧ZIPの一致を確認し、旧展開先と今回の試験フォルダをゴミ箱へ移動。ゴミ箱の記録を確認。完全削除なし。
- storage.cjs による作業前 2,700,496,101 バイト、作業後 2757630398 バイト（この記録を含む）。大容量候補は50MiB以上、100MiB以上とも0件。Gitの開始時差分なし。Commit、Push、公開なし。

## 変更ファイル

- assets/icons/PhotoMosaicLab.ico、PhotoMosaicLab.svg
- src/ の LabForm.cs、Admin6.cs、BankWindow.cs、Cinema.cs、Dialogs.cs、Discovery.cs、Editor6.cs、LiveView.cs、LocalViewer.cs、Main.cs、Manager.cs、Network.cs、Options7.cs、Quality6.cs、Report7.cs、Simple.cs、StudioHome.cs
- build.ps1、verify.ps1、起動.cmd、README.md、CHANGELOG.md
- docs/animal-world.md、docs/realtime.md、[開発完了記録](../../docs/PROJECT_COMPLETION_v1.1.3.md)、本記録