---
title: "ADR-0025: Frontend for GDS elements"
---

* Status: accepted

## Context and Problem Statement

The Early Years providers service needs a consistent, maintainable way to render Government Design System (GDS) components across its ASP.NET Core web application.

We need to decide whether to adopt the `GovUk.Frontend.AspNetCore` NuGet package or write plain raw HTML directly in Razor views.

## Considered Options

* Use the `GovUk.Frontend.AspNetCore` NuGet package to render GDS components via .NET tag helpers and helpers
* Write plain raw HTML directly in Razor views with GDS styles and assets

## Decision Outcome

* Chosen option: `GovUk.Frontend.AspNetCore` NuGet package. This reduces boilerplate markup, keeps dependencies aligned with the .NET ecosystem, and provides built-in support for ASP.NET Core form and validation patterns while still allowing raw HTML where custom layouts or edge cases require it.

### Consequences

* **Positive:** Less repetitive Razor markup and fewer lines of code through strongly typed tag helpers.
* **Positive:** Keeps core application dependencies within NuGet rather than introducing Node/NPM tooling into the ASP.NET Core build chain.
* **Positive:** Built-in support for standard GDS patterns and ASP.NET Core model/validation integration, with the option to fall back to raw HTML for custom layouts or specific component edge cases.
* **Negative:** Component updates depend on upstream package releases, which can lag behind new GDS releases.
* **Negative:** Adds a third-party NuGet dependency that must be pinned, verified, and kept up to date over time.
