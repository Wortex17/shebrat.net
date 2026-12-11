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

| Term                | Meaning                                                                                                  |
|---------------------|----------------------------------------------------------------------------------------------------------|
| **Core**            | Shared business logic libraries, used by one or more Hosts.                                              |
| **Host**            | A usage- and platform-specific executable version of an application, using Shebrat to set up its runtime. |
| **HostRuntime**     | A single execution of a Host.                                                                            |
| **HostRuntimeUser** | The abstract user executing a HostRuntime. Every Host is always tied to one.                             |
| **Client**          | A consumer of a Host. Multi-client hosts may have many; single-client hosts have exactly one.            |

### Example

```
Bookkeeping.Core      ← business logic, references other packages & libraries
 ├─ Bookkeeping.CLI   ← Host (command line executable)
 └─ Bookkeeping.ASP   ← Host (web server executable)
```

Both `Bookkeeping.CLI` and `Bookkeeping.ASP` are executable Host implementations sharing the same Core.

### Clients

Multi-tenant or multi-client Hosts (like ASP, which is itself a server) may serve further Clients.
Conceptually, Clients *always* exist in Shebrat. In single-client Hosts there is simply a single proxy Client.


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
