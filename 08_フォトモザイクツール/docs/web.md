# Web出力仕様 2.0

静的HTTP配信で利用します。出力フォルダ直下の index.html、viewer.js、style.css と manifest.json が入口です。ネットワーク経由で画像処理を依頼する機能はありません。

| 項目 | 意味 |
|---|---|
| version / start | 2.0 / 初期作品ID |
| works | 出力対象にチェックした生成済み作品の一覧 |
| id / target / name | 作品ID、目標画像のSHA-256、表示名 |
| width / height | Web用JPEGの実寸。通常出力の長辺は最大2048px |
| image / preview / map | 完成JPEG、縮小JPEG、配置JSONへの相対パス |
| experiments | B・Cの実験データを含む場合のみ true |

作品JSONの layout は v0.1.0 SchemaVersion 1.0 の配置構造です。Columns、Rows、TilePixels は生成時設定、Cells は行優先で0から採番します。X、Y、Width、Height は左上原点の正規化矩形です。Crop は向き補正後の画像に対する [左,上,幅,高さ] です。TintRGB は24ビットRGB整数、TintPercent は0～100です。MaterialId は素材ハッシュ、NextWorkId は遷移先または null です。shapes は余白計算用の素材縦横比、direct はC実験用の素材画像参照です。

通常出力は A のみです。10作品の人工データに限り、B用にプレビューと256px分割JPEGの2解像度、C用にトリミング・背景別の128px素材PNGを追加しています。分割画像は作品ID-列-行.jpg、素材は direct の値に .png を連結します。

.pml、catalog.json、キャッシュは配布しません。公開画像は描画済みビットマップから符号化します。ハッシュは匿名性を保証しません。作品名・画像内の文字や顔は出力前に確認してください。
