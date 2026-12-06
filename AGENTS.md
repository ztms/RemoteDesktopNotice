# エージェント行動規範

## 開発方針

- 個人開発の小規模アプリを前提とし、個人にとって見通しの良い必要十分なスタイルを採用する。
- 一般的と言われる方法論の中で、チーム開発および業務アプリを前提とした方法論を過剰に採用しない。

## プロジェクト概要

- [README.md](./README.md) を参照。

## 開発環境

- コンパイラは Windows 標準の .NET Framework 4.x 付属 `csc.exe`（`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`、C# 5.0 相当）を前提としており、.NET SDK や `.csproj` / `.sln` は使用しない。
- C# 6.0 以降の構文（文字列補間 `$"..."`、`nameof`、`?.`、`=>` による式形式メンバーなど）は使用しないこと。
- ビルドは [build.cmd](./build.cmd) で `src\*.cs` を直接コンパイルし、参照アセンブリは `System.dll`、`System.Drawing.dll`、`System.Windows.Forms.dll` のみとする（外部パッケージや NuGet は使用しない）。
- ソースファイルの文字コードは UTF-8（`.editorconfig` 準拠）とする。

## C#コーディング規約

- インデントはスペース4つとする。
- `if` 文などは、同じ行に1文だけを書く場合は波括弧 `{}` を省略し（例: `if (x != null) x.Dispose();`）、改行して複数行にする場合は、1文であっても必ず波括弧 `{}` を付ける。
- `namespace` は必要になるまで使用しなくてよい。
- `internal`、`sealed`、`readonly` などの修飾子は必要になるまで書かなくてよい。
- アクセス修飾子は `public` を付けるか、何も書かない（デフォルト）かの2択で問題なければそれでよい。
- プライベートフィールドに `_` 接頭辞は付けなくてもよい。
- イベントの型には標準の `EventHandler` / `EventHandler<T>` ではなく `Action` / `Action<T>` を使用してよい。
- 定数や設定値・UI文言は `Setting` クラスに集約し、フィールド名は視認性と読みやすさを優先してアンダースコア区切りを用いてよい。（例: `Tray_Headline`、`WTSSession_Unknown_Text`）
