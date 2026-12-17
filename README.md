# FixedDataBuilder

固定長ファイルやCSVを項目ごとに表示し、データの確認・編集やテスト結果の記録ができるWindowsアプリです。

## 起動画面

![起動画面。右上に「定義を開く」と「データを開く」が並びます](docs/main-startup-v1.0.41.png)

定義とデータはどちらからでも開けます。CSVは定義ファイルがなくても読み込めます。

## データを読み込んだ画面

![架空の受注データ8件。項目名・型・コメント・目盛りの下に各レコードが並び、選択した商品名の16進値と空白数が下部に表示されています](docs/main-loaded-v1.0.41.png)

2行目の商品名「色鉛筆□１２色」の「□」は全角スペースです。備考「･午前指定」の先頭の「･」は半角スペースです。セルを選ぶと、画面下部で空白の数と16進値（HEX）を確認できます。

## できること

- **[固定長ファイルやCSVを開く](docs/usage.md#データを開く)**　CSVやCOBOLコピー句の定義を使えます。CSVのデータから定義を自動生成して保存することもできます。
- **[桁や空白を確認する](docs/usage.md#表示編集)**　5桁ごとの目盛りを使って、先頭ゼロや空白の位置を確認できます。長い値は半角1桁・全角2桁で折り返せます。
- **[データと定義を編集する](docs/usage.md#表示編集)**　行を追加・複製・削除したり、項目名・型・長さ・コメントを変更して保存したりできます。
- **[ヘッダーと明細をまとめて見る](docs/usage.md#ヘッダー明細の確認)**　区分ごとに見出しや名称を表示し、未定義の区分や不正な値を警告色で示します。
- **[段組みで原文を読む](docs/usage.md#段組みビュー)**　ウィンドウの幅に合わせて原文を複数の段に並べ、ページ送りや全文検索ができます。
- **[入力と出力を見比べる](docs/usage.md#入力と出力の目視比較)**　上下の表を別々にスクロールできます。確認済みの印を保存して、続きから再開できます。
- **[テストデータを作る](docs/usage.md#テストデータとエビデンス)**　基準にする行を複製し、指定した項目に先頭ゼロ・最大桁数・空白などの条件を適用できます。
- **[テスト結果を画像で残す](docs/usage.md#テストデータとエビデンス)**　一覧を画像としてコピー・保存できます。分割画像はExcelの指定セルから順に貼り付けられます。

## ダウンロード

[v1.0.41 軽量版（Windows x64）をダウンロード](https://github.com/konikatsu/FixedDataBuilder/releases/download/v1.0.41/FixedDataBuilder-v1.0.41-win-x64-framework-dependent.zip)

軽量版は.NETを同梱しません。実行するPCに **.NET 8 Windows Desktop Runtime（x64）** が必要です。SDKは不要です。ZIPを展開し、フォルダー内の `FixedDataBuilder.exe` を起動してください。

画面例を試すには、[受注定義.csv](docs/examples/受注定義.csv) と [受注データ.csv](docs/examples/受注データ.csv) をそれぞれダウンロードします。「定義を開く」で受注定義を、「データを開く」で受注データを選び、CSVの読込条件を「UTF-8」「ヘッダーあり」にします。

[操作ガイド](docs/usage.md) · [文字コードの説明](docs/character-encodings.md)

## 検証状況

v1.0.41は製品版の起動を確認しました。ヘッダー・明細表示、定義の切り替え、比較表示、画像出力、Excelへの貼り付けなど、関連自動テスト171件に合格しました。

## 開発

C#／Windows Forms／.NET 8。Windows x64を対象としています。

```powershell
dotnet build tests/FixedDataBuilder.Tests/FixedDataBuilder.Tests.csproj -c Release -r win-x64 --no-self-contained
dotnet publish FixedDataBuilder/FixedDataBuilder.csproj -p:PublishProfile=Lightweight -o publish
```

[公開時の確認事項](docs/release-checklist.md)

## Windows 11 のスマート アプリ コントロール（SAC）に関する注意点

この配布版には電子署名がありません。**「スマート アプリ コントロールがこのアプリをブロックしました」** と表示された場合は、入手元がこのページの公式リリースであることを確認してください。

スマート アプリ コントロール（SAC）をオフにすると、**このPC上のすべてのアプリ**が対象になります。Windowsの更新状況や設定によっては、再びオンにする際にPCのリセットが必要です。管理されているPCでは管理者にご相談ください。

影響を確認したうえでオフにする場合は、**Windows セキュリティ → アプリとブラウザー コントロール → スマート アプリ コントロールの設定 → オフ** を選び、もう一度 `FixedDataBuilder.exe` を起動してください。Microsoft Defender のリアルタイム保護はオンのままにしてください。[Microsoft 公式FAQ](https://support.microsoft.com/ja-jp/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions)
