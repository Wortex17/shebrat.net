# Shebrat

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

## Trivia

### Pronunciation

Shebrat is pronounced `/ˈʒi.brat/`, like the Croatian *"Žibrat"*, i.e. **ZHEE-brat**.
* The *Ž* is the soft "zh" sound in "mea**s**ure" or "vi**s**ion".
* The *r* is rolled (a tongue-tip trill, as in Spanish or Italian)
* The *a* is as in "f**a**ther".
