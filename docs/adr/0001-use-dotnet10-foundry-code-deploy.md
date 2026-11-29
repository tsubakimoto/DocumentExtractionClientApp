---
status: accepted
date: 2026-11-29
deciders: @tsubakimoto
---

# ADR-0001: Use .NET 10 Foundry code deploy

## Context and Problem Statement

既存の `src/DocumentExtractionClientApp` は .NET 11 の Console App であり、PdfPig を使った PDF 文書抽出サンプルを含む。このアプリを残したまま、Microsoft Agent Framework を Microsoft Foundry Hosted Agent としてデプロイできる構成を追加する必要がある。

Foundry Hosted Agent の現行 C# code deploy runtime は `.NET 10` であり、`azd` からソースコードを ZIP 化して Foundry 側でビルドできる。一方、.NET 11 を維持する場合はコンテナと ACR の lifecycle を追加する必要がある。

## Decision Drivers

- 既存の .NET 11 Console App と、そのビルド・利用方法を維持する必要がある。
- Microsoft Agent Framework を Foundry Hosted Agent として追加する必要がある。
- `azd provision` と `azd deploy` の再現可能なデプロイフローを使う必要がある。
- Foundry の現行 C# code deploy runtime に合わせる必要がある。

## Considered Options

- .NET 10 + code deploy
- .NET 11 + container deploy

## Decision Outcome

選択肢: **".NET 10 + code deploy"**

理由: 既存の Console App を変更せずに Hosted Agent 用のコピーを追加でき、Foundry の現行 `dotnet_10` runtime と source code deployment に直接対応するため。

### Consequences

- 良い点: Dockerfile と ACR を追加せず、`azd` だけで source package のビルドと Hosted Agent deployment を行える。
- 良い点: 元の .NET 11 Console App と Hosted Agent を独立して進化させられる。
- 悪い点: 同じ PDF 抽出ロジックを持つプロジェクト間で target framework が `.NET 11` と `.NET 10` に分かれる。
- 悪い点: Foundry の C# code deploy runtime が変わるまで、Hosted Agent コピーの TFM は `net10.0` に合わせる必要がある。

## Validation

- `src/DocumentExtractionClientApp` が `net11.0` のままである。
- `src/DocumentExtractionHostedAgent` が `net10.0` の Web SDK プロジェクトである。
- `azure.yaml` の Hosted Agent service に `codeConfiguration.runtime: dotnet_10` がある。
- Hosted Agent service が `language: csharp` の code deploy を使い、Docker / ACR を要求しない。

## Pros and Cons of the Options

### .NET 10 + code deploy

- 良い点: Foundry の現行 runtime と remote source build に適合する。
- 良い点: Docker と ACR が不要で、`azd` の管理対象を減らせる。
- 中立: Hosted Agent 用のコピーを独立したプロジェクトとして作成する。
- 悪い点: 元の Console App と Hosted Agent の TFM が異なる。

### .NET 11 + container deploy

- 良い点: 元の Console App と Hosted Agent の TFM を揃えられる。
- 中立: コンテナイメージを管理する必要がある。
- 悪い点: Dockerfile、container registry、image build lifecycle を追加する必要がある。

## More Information

Not specified.
