---
status: accepted
date: 2026-11-29
deciders: @tsubakimoto
---

# ADR-0002: Use Responses PDF tool

## Context and Problem Statement

Hosted Agent から既存の PdfPig PDF 抽出処理を利用できるようにする必要がある。Foundry Hosted session では、利用者が PDF を session sandbox の `$HOME` 配下へアップロードできる。一方、upload 配下は信頼できない入力であり、コード、plugin、startup configuration として扱ってはならない。

Microsoft Agent Framework の Foundry Responses host は、ローカル C# function を tool として登録できる。利用者との対話から抽出対象の session file を指定し、PdfPig tool の結果を Responses API へ返せる。

## Decision Drivers

- `azd ai agent invoke` で対話できる Responses 互換エンドポイントが必要である。
- 既存の PdfPig 抽出処理を Agent Framework の機能として再利用する必要がある。
- Hosted session にアップロードされた PDF を安全な範囲で読み取る必要がある。
- PDF upload path を untrusted data として扱う必要がある。

## Considered Options

- Responses + local PDF tool
- Invocations + JSON request

## Decision Outcome

選択肢: **"Responses + local PDF tool"**

理由: Agent Framework の標準的な対話、response history、streaming、Hosted session file と整合し、PdfPig をローカル tool として公開できるため。

### Consequences

- 良い点: `azd ai agent invoke` と Foundry agent playground から同じ Hosted Agent を対話利用できる。
- 良い点: 既存の PdfPig 抽出ロジックを再利用しつつ、tool schema と Agent instructions で機能を公開できる。
- 悪い点: file path を model の tool call に渡すため、tool 側で session root の境界を厳格に検証する必要がある。
- 悪い点: scan-only PDF の OCR はこの構成では処理できない。

## Validation

- Agent service の protocol が Responses 2.0.0 である。
- `AIFunctionFactory.Create` で PDF 抽出 function が登録される。
- PDF path が session `$HOME` 配下であること、`.pdf` であること、platform の upload 上限以下であることを検証する。
- remote test で session file をアップロードし、PdfPig tool の結果を含む Responses invocation が成功する。

## Pros and Cons of the Options

### Responses + local PDF tool

- 良い点: Agent Framework の対話、streaming、response history と整合する。
- 良い点: `azd ai agent invoke`、playground、Hosted session files を共通で利用できる。
- 中立: model が tool 呼び出しを判断する。
- 悪い点: tool path validation と instructions が必要。

### Invocations + JSON request

- 良い点: file path を明示した決定的な JSON request を使える。
- 中立: custom request / response schema を管理する。
- 悪い点: Responses の対話体験と response history を直接利用できない。

## More Information

Not specified.
