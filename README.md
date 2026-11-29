# Document Extraction Client App

PdfPig、Open XML SDK と Microsoft Foundry Hosted Agent を使った文書抽出のサンプルです。

## Projects

- `src/DocumentExtractionClientApp`
  - .NET 11 Console App
  - 引数で指定した text-layer PDF または `.docx` の outline を表示します。
  - `.docx` は `WordDocumentExtractionClient.ExtractAsync` で本文テキストと見出しレベルを抽出します。
- `src/DocumentExtractionHostedAgent`
  - .NET 10 Microsoft Agent Framework agent
  - Foundry Hosted Agent の Responses 2.0.0 endpoint として動作します。
  - Hosted session の `$HOME` 配下にアップロードされた PDF を PdfPig のローカルツールで抽出します。

PdfPig は PDF に埋め込まれた text layer を読みます。scan-only PDF の OCR は対象外です。
Open XML SDK は `.docx` の本文と見出しを読みます。`.docm`、旧 `.doc`、表、埋め込み画像は対象外です。

## Prerequisites

- .NET 10 SDK 以上
- Azure Developer CLI 1.27.1 以上
- Azure CLI
- `azure.ai.agents` 1.0.0-beta.16 以上
- Azure subscription
- 新しい Foundry Project を作成する Resource Group の `Owner` 権限
- Hosted Agent を配置するための `Foundry Project Manager` 権限

Azure CLI と azd にログインします。

```powershell
az login
azd auth login
```

Foundry workflow から `azd` を実行する場合は、command ごとに次を設定します。

```powershell
$env:AZURE_DEV_USER_AGENT = "microsoft_foundry_skill"
```

## Console App

```powershell
dotnet run --project src/DocumentExtractionClientApp/DocumentExtractionClientApp.csproj -- path/to/document.pdf
dotnet run --project src/DocumentExtractionClientApp/DocumentExtractionClientApp.csproj -- path/to/document.docx
```

## Hosted Agent local run

```powershell
dotnet test tests/DocumentExtractionHostedAgent.Tests/DocumentExtractionHostedAgent.Tests.csproj
dotnet build src/DocumentExtractionHostedAgent/DocumentExtractionHostedAgent.csproj
Copy-Item src/DocumentExtractionHostedAgent/.env.example `
    src/DocumentExtractionHostedAgent/.env
dotnet run --project src/DocumentExtractionHostedAgent/DocumentExtractionHostedAgent.csproj
```

`.env` には、既存の Foundry Project endpoint と model deployment 名を設定します。

```dotenv
FOUNDRY_PROJECT_ENDPOINT=https://<resource>.services.ai.azure.com/api/projects/<project>
AZURE_AI_MODEL_DEPLOYMENT_NAME=gpt-6-luna
```

local readiness endpoint は `http://localhost:8088/readiness`、Responses endpoint は `http://localhost:8088/responses` です。`.env` は git 管理対象外です。

## Azure model preflight

`azure.yaml` は、`northcentralus` で確認済みの次の model deployment を定義しています。

- model: `gpt-6-luna`
- version: `2026-09-22`
- format: `OpenAI`
- SKU: `GlobalStandard`
- capacity: `10`
- Responses / agentsV2: supported

別の subscription や region を使う場合は、provision 前に catalog と quota を確認します。

```powershell
$subscription = "<subscription-id-or-name>"
$region = "northcentralus"
$model = "gpt-6-luna"

az cognitiveservices model list `
  --location $region `
  --subscription $subscription `
  --query "[?model.name=='$model']" `
  --output json

az cognitiveservices usage list `
  --location $region `
  --subscription $subscription `
  --output json
```

model が unavailable、または capacity 10 の quota がない場合は `azd provision` を実行しないでください。

## azd environment

初回 clone では environment を作成し、non-secret の resource 情報を設定します。

```powershell
azd env new dev
azd env set AZURE_SUBSCRIPTION_ID "<subscription-id>"
azd env set AZURE_LOCATION "northcentralus"
azd env set AZURE_AI_PROJECT_NAME "document-extraction-project"
azd env set AZURE_AI_MODEL_DEPLOYMENT_NAME "gpt-6-luna"
```

`.azure/` は git 管理対象外です。`azd env get-values` は secret を含め得るため、ログや source control に出力しないでください。

## Provision

`azure.yaml` の `infra.provider: microsoft.foundry` が Foundry Project と model deployment を作成します。`monitoring.enabled: false` のため、Application Insights と Log Analytics は作成しません。

```powershell
azd provision --preview --no-prompt
azd provision --no-prompt
```

この repository では `rg-dev`、AI Services account、`gpt-6-luna` deployment、`document-extraction-project` を作成します。code deploy のため ACR は不要です。

## Deploy

Hosted Agent を deploy し、version と endpoint を確認します。

```powershell
azd package document-extraction-agent --no-prompt
azd deploy document-extraction-agent --no-prompt
azd ai agent show document-extraction-agent --output json
```

agent の `status` が `active`、runtime が `dotnet_10`、protocol が `responses` / `2.0.0` であることを確認します。

## PDF upload and remote invoke

Hosted session に file を先に upload する場合は session を明示作成します。

```powershell
azd ai agent sessions create document-extraction-agent 1 --no-prompt --output json
azd ai agent files upload `
    --file path/to/document.pdf `
    --target-path sample.pdf `
    --agent-name document-extraction-agent
azd ai agent files list --agent-name document-extraction-agent --output table
```

同じ session で PDF 抽出を依頼します。

```powershell
azd ai agent invoke document-extraction-agent `
    "Extract sample.pdf from the current hosted session and quote the exact extracted text."
```

PDF tool は次のファイルだけを許可します。

- Hosted session の `$HOME` 配下
- `.pdf` 拡張子
- 50 MB 以下
- session root の外へ移動する path を含まない

確認後、compute を停止します。

```powershell
azd ai agent sessions stop "<agent-session-id>" --no-prompt
```

## Cleanup

```powershell
azd down
```

`azd down` は現在の environment が作成した Resource Group、Foundry Project、model deployment、Hosted Agent を削除できます。永続 data 削除の影響と対象 resource 一覧を確認してから実行してください。

## Architecture decisions

- [ADR-0001: Use .NET 10 Foundry code deploy](docs/adr/0001-use-dotnet10-foundry-code-deploy.md)
- [ADR-0002: Use Responses PDF tool](docs/adr/0002-use-responses-pdf-tool.md)
- [ADR-0003: Use Open XML for DOCX extraction](docs/adr/0003-use-openxml-for-docx.md)
