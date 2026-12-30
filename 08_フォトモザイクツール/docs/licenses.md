# v1.0.0 依存ソフトウェア・素材一覧

ローカル利用の監査記録です。第三者配布の承認は未完了です。配布地域・商用利用・特許・ライブラリのリンク方法を含む判断は別途必要です。

|対象と確認版|配布ZIP|出典、条件と未決事項|
|---|---|---|
|Windows x64 / .NET Framework 4.8、Windows Forms、GDI+、WIC|OS側|Windowsのライセンスに従って使用。HEIF等のOS拡張は環境依存|
|winsqlite3.dll 3.53.4（試験PCのファイル版）|OS側|[SQLite本体](https://www.sqlite.org/copyright.html)はパブリックドメイン。WindowsのシステムDLLは複製しない|
|[QRCoder 1.6.0](https://www.nuget.org/packages/QRCoder/1.6.0)|あり|[MIT](https://github.com/codebude/QRCoder/blob/master/LICENSE.txt)。著作権・許諾文をQRCoder-LICENSE.txtに保持|
|[Magick.NET-Q8-x64 と Core 15.1.2](https://www.nuget.org/packages/Magick.NET-Q8-x64/15.1.2)|あり|[Apache 2.0](https://github.com/dlemstra/Magick.NET/blob/main/License.txt)。Apache-2.0.txt、Notice.txtを保持。ネイティブ依存には別条件あり|
|[ImageMagick 7.1.2-37](https://www.imagemagick.org/script/license.php)|Native DLLに含む|ImageMagick License。表示・条件保持。下記依存の確認も必要|
|libwebp 1.6.0、aom 3.15.3、libjpeg-turbo 3.2.1、libpng 1.6.59|Native DLL付属通知に記載|BSD系、AOMの特許条項、IJG・BSD・zlib系、PNGライセンス等。各通知・加工条件の適用を確認|
|libheif 1.23.7、libde265 1.1.3|同上|LGPL系。対応ソース、再リンク可能性、変更内容、HEVCの利用条件を確認。[0.5のソース参照](v5.md)|
|[OpenH264 2.7.0](https://github.com/cisco/openh264/blob/master/LICENSE)|同上|BSD系の通知と特許条件は別。Cisco配布バイナリと同じ特許取扱いを仮定しない|
|[FFmpeg / ffprobe](https://ffmpeg.org/legal.html) N-112634-gf2687a3b69-20231101|なし|ユーザー指定の別プロセス。試験版はGPL・version3・libx264有効。ビルドごとに条件が異なる|
|[x264](https://www.videolan.org/developers/x264.html) / H.264、FFmpeg内蔵AAC|動画用バイナリなし|外部FFmpegの構成に依存。x264のGPLまたは別契約、映像・音声の特許と用途を別途確認。独立した版番号は未確認|
|[TensorFlow Flowers](https://www.tensorflow.org/datasets/catalog/tf_flowers) flower_photos|なし|取得したアーカイブのLICENSE.txtは[CC BY 2.0](https://creativecommons.org/licenses/by/2.0/)。縮小・切抜き・色補正・モザイク化。作者別情報は開発側の evidence/v0.4/flowers/CREDITS.txt、evidence/v0.5/CREDITS.txt 等を維持|
|人工サンプル world10/30/100、photo13、bank100|あり|[0.3](v3.md)・[0.5](v5.md)の試験用人工画像。実写真の花は含めない。再配布前に素材ごとに来歴・利用条件の最終確認が必要|
|効果音、BGM|効果音実装のみ|0.9のWeb Audioによる合成効果音。0.8の試験用合成WAVを短尺試験に再使用。BGMファイルと動画は同梱なし。利用者の音源は権利確認が必要|
|Node.js、Playwright、Chromium、WebKit|なし|検証に使用する開発環境。利用者のWindowsアプリ起動には不要|

Native DLLの全依存の名称・版・原文・ソース位置は同梱の Notice.txt を参照してください。上表は主要項目の抜粋で、法的な適合性保証ではありません。ソースでは vendor/ と vendor/codecs/ に原文を保管しています。各依存のソース提供・再リンク条件、特許、第三者提供するサンプルの来歴が確定するまではローカル利用に限定してください。
