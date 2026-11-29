---
status: accepted
date: 2026-11-30
deciders: @tsubakimoto
---

# ADR-0003: Use Open XML for DOCX extraction

## Context and Problem Statement

`src/DocumentExtractionClientApp` は PdfPig で text-layer PDF を抽出する Console App であり、現在は Word 文書を読み取れない。既存のローカル実行構成と `DocumentExtractionClient` contract を維持したまま、`.docx` の本文テキストと見出し情報を抽出できるようにする必要がある。

今回の対象は Console App のみとする。Hosted Agent、`.docm`、旧 `.doc`、表、埋め込み画像は対象外である。

## Decision Drivers

- `.docx` の段落と見出しをローカル環境で抽出する必要がある。
- 既存の非クラウド Console App 構成を維持する必要がある。
- 外部プロセス、追加サービス、ネットワーク、認証への依存を増やさずに動作する必要がある。
- 既存の PDF 抽出動作を維持する必要がある。

## Considered Options

- Open XML SDK で直接抽出
- LibreOffice 変換後に PDF として抽出
- Azure AI サービスに文書解析を委譲

## Decision Outcome

選択肢: **"Open XML SDK で直接抽出"**

理由: `.docx` の Open XML 構造をローカルで直接読み取り、本文と見出しを外部プロセスやクラウドサービスなしで抽出できるため。

### Consequences

- 良い点: 既存 Console App のローカル実行モデルと認証不要の特性を維持できる。
- 良い点: 段落スタイルや outline level から見出し情報を取得できる。
- 良い点: Word 文書の抽出と既存 PDF 抽出を、同じ Console App から利用できる。
- 悪い点: Open XML の文書構造を読み取る処理を repository 内で保守する必要がある。
- 悪い点: Word UI の視覚的な page layout、表、埋め込み画像は初回対応の抽出対象外である。

## Validation

- Console App の package reference に Open XML SDK が追加されている。
- `.docx` の本文テキストと見出しレベルが抽出されるテストが通る。
- `WordDocumentExtractionClient` が `DocumentExtractionClient` を継承し、`ExtractAsync` から Open XML の実抽出処理を行う。
- `.docx` 以外の未対応形式が明示的に拒否される。
- 既存の `.pdf` 抽出動作を回帰テストと手動実行で確認できる。
- `src/DocumentExtractionHostedAgent` と Azure deployment の構成が変更されていない。

## Pros and Cons of the Options

### Open XML SDK で直接抽出

- 良い点: `.docx` をローカルで直接読み取れる。
- 良い点: 段落、スタイル、見出し情報を外部プロセスなしで取得できる。
- 中立: Open XML document structure への対応を実装する必要がある。
- 悪い点: Office が行う高度な layout rendering は再現しない。

### LibreOffice 変換後に PDF として抽出

- 良い点: 既存の PdfPig 経路を再利用できる。
- 悪い点: LibreOffice の外部プロセスと環境依存が追加される。
- 悪い点: 見出しなどの文書構造情報が変換時に失われる可能性がある。

### Azure AI サービスに文書解析を委譲

- 良い点: クラウド側の文書解析機能を利用できる。
- 悪い点: 認証、ネットワーク、service dependency、利用コストが追加される。
- 悪い点: 現在のローカルサンプル構成から大きく変更する。

## More Information

- [ADR-0001: Use .NET 10 Foundry code deploy](0001-use-dotnet10-foundry-code-deploy.md)
- [ADR-0002: Use Responses PDF tool](0002-use-responses-pdf-tool.md)
