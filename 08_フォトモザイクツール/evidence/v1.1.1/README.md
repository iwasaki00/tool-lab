# PHOTO MOSAIC LAB v1.1.1　UX & STABILITY FIX

## 実機報告と修正

- 簡易版の固定座標により、旧見出し (34,48,790,56) とメニュー (730,25,125,42) が94×19 px重なっていた。旧コードの GetChildAtPoint(750,60) は完成見出しの Label を返した。作成画面も同一配置。ヘッダーをスクロール領域外に置き、TableLayoutPanel の別列に分け、サイズ不足時には本文をスクロールする。小さなウィンドウでは長い見出しを省略する。
- 旧ビューアーの H はフォームの KeyDown 頼みで、非表示時に復帰ボタンがなく、Esc は停止と全画面解除も行っていた。報告時のフォーカス・キー経路自体は特定できていない。キー処理を ProcessCmdKey と KeyPreview で受け、非表示時に限り Esc は復帰を優先。マウス用の「メニュー表示」を常設し、非表示直後4.5秒間案内する。右クリックは既存の戻る操作を維持。入力中の速度欄と他のダイアログはショートカットの対象外。
- v1.1.0 の通常の ShowDialog 経路で、4作品目に閉じて System.ArgumentException「使用されたパラメーターが有効ではありません。」を再現した。旧 FormClosed で frame.Dispose() が先に走り、復帰後に解放済みの Preview を複製した。再現用ビルドの呼出し順は StudioHome.View (StudioHome.cs 263行) → LiveView.Snapshot (LiveView.cs 266行) → LiveFrame.Copy (LiveEngine.cs 60行) → System.Drawing.Image.Clone()。旧試験の非モーダル表示ではこの復帰処理を通らなかった。
- 修正版は終了フラグ、タイマー停止、生成キャンセル、未反映画像と描画バッファの破棄の後、最後の完成フレームだけを TakeFrame で親画面へ渡す。閉じたフォームにワーカーから通知しない。中止後の結果は要求単位で破棄する。親画面は既存の素材バンクを保持。例外時のみローカルの viewer-errors.log に日時・版・操作・階層・状態と例外を残す。

## 限定検証

ANIMAL WORLD の既存1,000枚を利用。自動テストは LAB8 ビルドの --live-test と、末尾 ux111 の新規出力先を使用。実際の親画面からモーダル表示し、フォームのキー前処理・ボタン操作・Close を呼び出した。結果は check.txt。

- 作成・完成画面の100/125/150%相当の寸法とフォント、最大化・復元、650×460、スクロール時のメニュー領域と文字サイズを確認。OS側のDPI設定変更、複数モニター間の移動、ユーザー実機での再確認は対象外。
- 通常・全画面のH、Esc、右上の復帰ボタン、コンボボックスからのH、繰り返し、自動鑑賞中の切り替え、狭い鑑賞画面での折り返しを確認。作品・倍率・履歴・自動鑑賞状態の維持を検査。
- 12回開閉。静止、手動拡大、自動、次作品生成要求直後、先読み要求直後、非表示、全画面、4階層移行後、履歴復元中、再度の表示など。各回で親画面のプレビューと現在の配置を検査。終了後に現在の配置からPNGを書き出し再読込。保存ダイアログの手動操作、全ての処理タイミング、10分探索、従来版の網羅試験は未実施。
- 修正前の欠けを確認できる画面は lab/ux111/modal-screens/printed.png、例外は lab/ux111/before-screens/ui-error.txt、座標判定は lab/ux111/hit-screens/、修正後の画像と保存結果は lab/ux111/t2ux111/ にローカル保存。DrawToBitmap は子コントロールの重なり順を実画面どおりに描かない場合がある。

## 変更ファイル

- src/StudioHome.cs、src/LiveView.cs、src/LiveEngine.cs、src/LiveRequest.cs で画面、所有権、終了処理、ログを修正。
- src/LiveFixTest.cs、src/LiveTest.cs に限定試験を追加。
- src/Main.cs、src/BankWindow.cs、src/Cinema.cs、src/Discovery.cs、build.ps1、verify.ps1、起動.cmd は版表記・出力先を更新。
- README.md、CHANGELOG.md、docs/realtime.md と本記録を更新。

## 配布確認

Windows x64 Release 成功。dist/PhotoMosaicLab-1.1.1-win-x64.zip は56,628,144バイト。プロジェクト直下と日本語・空白入りの新規展開先の両方で起動.cmdから簡易版のタイトル、応答、ファイルバージョン1.1.1.0、終了を確認。終了コードは取得できていない。別PCは未検証。

