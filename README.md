# TeaPie - API Testing Framework

[![NuGet](https://img.shields.io/nuget/v/TeaPie.Tool)](https://www.nuget.org/packages/TeaPie.Tool/)
[![NuGet downloads](https://img.shields.io/nuget/dt/TeaPie.Tool)](https://www.nuget.org/packages/TeaPie.Tool/)
[![License](https://img.shields.io/github/license/Kros-sk/TeaPie)](LICENSE)
[![Build](https://github.com/Kros-sk/TeaPie/actions/workflows/pipeline.yml/badge.svg)](https://github.com/Kros-sk/TeaPie/actions)

![Logo](logo.png)

TeaPie is a **lightweight API testing framework** designed for **automation-friendly, scriptable API testing** with `.http` and `.tp` files.
It provides **pre-request scripting, post-response validation, retry strategies, flexible authentication, environments support and custom test directives**.

**Built for AI coding agents.** Tests are plain text files that live next to your backend code, so an agent like Claude Code can write them, run them with `teapie test`, read the failures and fix them, and every change shows up in your pull request. Install the [TeaPie plugin](#-ai-agent-skills) and ask your agent to cover an endpoint with integration tests.

```http
// add-car-req.http
# @name AddCar
## TEST-EXPECT-STATUS: [201]
## TEST-HAS-BODY
POST {{ApiBaseUrl}}/cars
Content-Type: application/json

{ "brand": "Skoda", "model": "Octavia", "year": 2024 }
```

Need more than status checks? Add a C# script next to the request and assert anything with xUnit:

```csharp
// add-car-test.csx
await tp.Test("New car should be returned with an id.", async () =>
{
    dynamic car = await tp.Responses["AddCar"].GetBodyAsExpandoAsync();
    NotNull(car.id);
});
```

## 📖 Documentation

📚 **Complete documentation is available in the** **[Wiki](https://kros-sk.github.io/TeaPie/docs/introduction.html)**.

## 🚀 Features

✅ **Universal HTTP Requests Definition** – Define HTTP requests using `.http` files

✅ **Flexible Test Structure** – Use multi-file (`.http` + `.csx`) or single-file (`.tp`) format based on your needs

✅ **Pre-Request & Post-Response Scripts** – Extend HTTP request with C# scripts for data

✅ **Templating Loops** – Repeat a request for every item of a collection with `{% for %}`, and use `{% if %}` / `{% assign %}` in `.http` and `.tp` files that opt in with `## TEMPLATE` ([docs](https://www.teapie.fun/docs/templating-loops.html))

✅ **Custom Authentication Providers** – Supports OAuth2 & user-defined authentication providers

✅ **Retry Strategies** – Customize retry logic for API failures

✅ **Environment Support** – Run your tests on any environment and change it dynamically

✅ **Custom Reporting** - Apart of Console and JUnit XML reporting, you can specify own reporters

✅ **Easy Versioning** – Collections of the tests can be part of (backend) repository and changes are easily visible on PRs

✅ **Extensible & Open Source** – Project is ready-to-be extended due to its pipeline design pattern

## 📦 Installation

### Install via NuGet

To install **TeaPie CLI**, use the following command:

```sh
dotnet tool install -g TeaPie.Tool
```

To install the framework in your project:

```sh
dotnet add package TeaPie
```

## 🤖 AI Agent Skills

TeaPie provides AI Agent Skills that help AI assistants write, run and debug your tests.

In **Claude Code**, install the TeaPie plugin:

```text
/plugin install teapie --marketplace Kros-sk/TeaPie
```

On older Claude Code versions, add the marketplace first with `/plugin marketplace add Kros-sk/TeaPie`, then run `/plugin install teapie@teapie`.

For other agents, or to commit the skill into your repository, use the CLI:

```sh
teapie install-skills
```

This will download skills into `.claude/skills/teapie/` in your project. For more details, see the [AI Agent Skills documentation](https://kros-sk.github.io/TeaPie/docs/ai-agent-skills.html). Documentation for LLMs is available at [llms.txt](https://www.teapie.fun/llms.txt).

## ⚡ Quick Start

Create a new test case:

```sh
teapie generate <test-case-name>
```

Run all test cases in a collection:

```sh
teapie test demo
```

Execute a single test case:

```sh
teapie test ".\demo\Tests\002-Cars\002-Edit-Car-req.http"
```

Or run a single-file test case (`.tp`):

```sh
teapie test ".\demo\Tests\002-Cars\004-Car-Operations.tp"
```

For more usage details, visit the **[Wiki](https://kros-sk.github.io/TeaPie/docs/introduction.html)**.

## 🤝 Contributing

We welcome contributions! Please check out the [Contribution Guide](CONTRIBUTING.md) for details on how to get involved.

## 📝 License

TeaPie is licensed under the **MIT License**. See the [LICENSE](LICENSE) file for details.
