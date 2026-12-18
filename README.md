# Shebrat

[![Build](https://github.com/Wortex17/shebrat.net/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Wortex17/shebrat.net/actions/workflows/ci.yml)
[![Coverage](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fwortex17.github.io%2Fshebrat.net%2FSummary.json&query=%24.summary.linecoverage&suffix=%25&label=coverage&color=blue)](https://wortex17.github.io/shebrat.net/)
[![Latest release](https://img.shields.io/github/v/release/Wortex17/shebrat.net)](https://github.com/Wortex17/shebrat.net/releases/latest)
[![NuGet](https://img.shields.io/nuget/v/Infrablack.Shebrat.Core)](https://www.nuget.org/packages/Infrablack.Shebrat.Core)
[![License](https://img.shields.io/github/license/Wortex17/shebrat.net)](https://github.com/Wortex17/shebrat.net/blob/main/LICENSE)

Shebrat is a personal bootstrap & launchpad project.
A collection of libraries and setups used to quickly get new apps off the ground, tuned for experimentation and multi-platform targeting.

In some form, it is a spiritual successor to my decade-long **lvl2** project.
Shebrat tries to be a leaner alternative to lvl2's pretty heavy core setup, focusing especially on:

* **Host & Session Management**
* **A Unified Preference System**
* **A Unified Module System**


## Application Structure

Shebrat comes with some opinions on how applications should be built, though most of them are optional to follow.
In short, a project's business logic lives in its **Engine**, built with and around Shebrat, and its executables are the Engine's **Hosts**.
Each run of a Host is a **HostRuntimeSession**, run by a **HostUser** in one of their **Profiles**, and may serve **Clients**.

See [Application Structure](docs/ApplicationStructure.md) for the levels, the settings layers and their default locations.


## Host & Session Management

An abstract design, with the core implementation fully based on Microsoft's host builder and service (DI) design.

Sessions are seen as a composition of fleeting and persisted sessions:

* **Runtime Sessions** are non-persistent and tied to the lifetime of a single application run.
* **Host Sessions** pertain to the Host of the application.
  Different executable builds of different Host implementations count as separate Hosts -
  e.g. a CLI executable and an ASP executable are each considered their own Host.


## Preference System

An abstract, multi-layer preference system with:

* optional persistence
* read-only layers
* layered value resolution


## Module System

Fully based on Microsofts service design.
The module registry and module runner act as the modular driver of any Shebrat-based application.

Strives to make it easy for a Host to register its own Host modules and extend functionality in a SOP manner.

## AI Usage

Seeing as the practical use of AI coding assistants and coding agents is explicitly asked for in the job market, I started using them more deliberately in selected projects and labeling those projects accordingly. For every project, I define up front a category for how AI is to be used in it:

- **AI-free / handcrafted**
- **Assisted**
- **Heavily assisted**
- **Agent-driven**

This project is in the **assisted** category, with code production split roughly 50/50 between human and AI coding assistants.

- **Contains AI-generated code.** AI-assisted commits are marked with bylines.
- **Reviewed by humans.** Generated code is reviewed by a human.
- **Reviewed by AI.** Handwritten code is (sometimes) reviewed by AI assistants.
- **Human-driven design.** Architecture and design are heavily human-driven, as letting coding agents decide on architecture has proven insufficient and consistently falls short of my expectations.
- **Hosted on GitHub.** Assisted and AI-generated projects are hosted on GitHub, where I have fewer qualms about them being scraped. Handcrafted projects are hosted on my other repository platforms, including Codeberg.
- **This is a hobby project.** It is not only an exercise in AI-assisted coding, so bouts of fully handcrafted commits are to be expected. The learning experience (and TBH fun) is as much a goal as the end product.

## Trivia

### Pronunciation

Shebrat is pronounced `/ˈʒi.brat/`, like the Croatian *"Žibrat"*, i.e. **ZHEE-brat**.
* The *Ž* is the soft "zh" sound in "mea**s**ure" or "vi**s**ion".
* The *r* is rolled (a tongue-tip trill, as in Spanish or Italian)
* The *a* is as in "f**a**ther".
