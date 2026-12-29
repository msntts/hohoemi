# hohoemi

ウェブ会議中に、みんなのコメントや絵文字を画面の上に流す Windows アプリ。
流れるコメントはクリックを素通しするので、下の会議アプリや資料はそのまま操作できます。

## 使い方

実行には [.NET 11 デスクトップ ランタイム](https://dotnet.microsoft.com/download/dotnet/11.0) が必要です。

1. MQTT の中継サーバー ([mosquitto](https://mosquitto.org/) など) を用意する
2. `Hohoemi.exe` と同じフォルダーの `hohoemi.conf` を書き換える

   ```json
   {
     "Type": "Mqtt",
     "Channel": "CHANGE_HERE",
     "IP": "127.0.0.1",
     "Port": "1883"
   }
   ```

   `Channel` は、コメントを共有したい人たちで合わせます。2.x の設定ファイルもそのまま使え、2.x の人とも一緒に使えます。
3. `Hohoemi.exe` を実行する

通信は暗号化されません。信頼できるネットワークの中で使ってください。

`Hohoemi.exe --demo` で、通信せずに見本のコメントを流せます。

## 特殊コメントを増やす

`Reactions/reactions.json` に1行足すと、ボタンが増えます。

```json
{ "id": "logo", "emoji": "⭐", "motion": "big", "image": "logo.png" }
```

- `motion`: `flow` (流れる)、`bounce` (跳ねる)、`big` (大きく出る)、`rain` (降る)
- `image`: 省略できます。`Reactions` フォルダーに置いた画像を、絵文字の代わりに流します
- 同じ `id` を持っていない相手には、`emoji` が流れます

## 開発

[.NET 11 SDK](https://dotnet.microsoft.com/download) と、VS Code の C# 拡張を使います。Visual Studio は要りません。

```powershell
dotnet run --project src/Hohoemi.App -- --demo
dotnet test --solution src/hohoemi.slnx
```

| フォルダー | 中身 |
|---|---|
| `src/Hohoemi.Core` | 通信、履歴、流す段の計算。画面を持たない |
| `src/Hohoemi.App` | 画面 (WPF) |
| `tests/Hohoemi.Tests` | テスト |
| `domain` | 業務ルール |
| `HohoemiWebsocketAdapter` | MQTT を通せない環境向けの変換プログラム |
