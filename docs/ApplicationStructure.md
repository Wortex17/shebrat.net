# Application Structure

Shebrat is a bootstrapper with a core launchpad. It never contains business logic of its own.
Applications built with it follow the structure described here; Shebrat's settings and session management assume it.


## Levels

A project defines its shared business logic in its **Engine**, built with and around Shebrat.
The project also defines **Hosts**: executables based on or using the Engine.
A Host's build contains built-in defaults, as well as sidecar configuration packaged with the executable.

Running a Host starts a **HostRuntimeSession**, which ends when that Host stops.
It usually lasts as long as the executable, but a process may also run several Hosts, at the same time or one after another.
Every HostRuntimeSession has a **HostUser**, usually representing the system user that launched it.
It also runs in a **Profile** of its HostUser, keeping its data apart from other Profiles, like the profiles of Firefox or Chrome.
A Profile spans all Hosts of the Engine; when none is chosen, the default Profile is used, named `default` unless overriden by the engine source code.
While it runs, the HostRuntimeSession reads and writes caches, settings and session state in the places of the system it runs on, its HostUser and its Profile. It only lives in memory itself.

A Host may serve **Clients**, eg. the frontends connected to a server.
Conceptually, Clients always exist: a single-client Host simply has one proxy Client.

| Level           | What it is                                                                                 | Example                        |
|-----------------|--------------------------------------------------------------------------------------------|--------------------------------|
| **Shebrat**     | The bootstrapper and launchpad. Provides the setup, but no business logic.                 | Shebrat                        |
| **Engine**      | A project's shared business logic, built with and around Shebrat; possibly a framework itself. | Sample                     |
| **Host**        | An executable based on or using the Engine. Different executables are different Hosts.     | `sample-server`, `sample-cli` |
| **HostRuntimeSession** | One run of a Host, from its start to its stop; usually the lifetime of the executable. |                       |
| **HostUser**    | The user a HostRuntimeSession runs as, usually the system user that launched it.                  |                                |
| **Profile**     | Separate data of a HostUser for all Hosts of the Engine, eg. to debug without touching the usual data. | `default`, `debug` |
| **Client**      | A consumer of a Host. Multi-client Hosts may have many; single-client Hosts have one.      | A browser using `sample-server` |

The Engine is conceptual: Shebrat knows it by its name only.
That name keeps the files and folders of different Engines apart, while the Hosts of one Engine share them.

### Example

```
Bookkeeping.Engine    ← business logic, references other packages & libraries
 ├─ Bookkeeping.CLI   ← Host (command line executable)
 └─ Bookkeeping.ASP   ← Host (web server executable), serving browser Clients
```

Both `Bookkeeping.CLI` and `Bookkeeping.ASP` are Hosts of the Engine `Bookkeeping`.


## Sessions

Sessions hold the state of the work, eg. what was open and where; Profiles hold the settings.
A running Host has three sessions, which know each other while it runs:

| Session                | Belongs to                 | Lives                                   |
|------------------------|----------------------------|-----------------------------------------|
| **EngineSession**      | The Profile                | Usually persisted, shared by all Hosts  |
| **HostSession**        | The Profile and the Host   | Usually persisted                       |
| **HostRuntimeSession** | The run of the Host        | Only in memory                          |

* The **EngineSession** is created on the first launch of any Host in its Profile, the **HostSession** on the first launch of its Host in that Profile.
  Every later HostRuntimeSession continues them where the last one ended.
* The **HostRuntimeSession** is the run of the Host itself, see [Levels](#levels). The `HostRuntime` settings layer lives exactly as long.


## Settings Layers

Settings are resolved through layers; a higher layer overrides the lower ones.
`Engine…` layers apply to all Hosts of the Engine, `Host…` layers to the running Host only.

The order follows two rules:

* **For the system and the HostUser, the Host overrides the Engine**, and then the HostUser overrides the system:
  a setting for one Host is more specific than one for all Hosts, so `HostSystem` overrides `EngineUser`.
* **The Profile overrides all of them**, as it is the narrowest scope.

| Layer            | Source                                                    | Writable                  | Persisted                          |
|------------------|-----------------------------------------------------------|---------------------------|------------------------------------|
| **HostDefault**  | The Host's code                                           | No, read-only after setup | No                                 |
| **HostPackage**  | A sidecar file packaged with the Host executable          | No                        | No, only loaded                    |
| **EngineSystem** | Machine-wide, for all Hosts of the Engine                 | Yes                       | If the HostUser may write there    |
| **EngineUser**   | The HostUser, for all Hosts of the Engine                 | Yes                       | Yes                                |
| **HostSystem**   | Machine-wide, for this Host                               | Yes                       | If the HostUser may write there    |
| **HostUser**     | The HostUser, for this Host                               | Yes                       | Yes                                |
| **EngineProfile**| The Profile, for all Hosts of the Engine                  | Yes                       | Yes                                |
| **HostProfile**  | The Profile, for this Host                                | Yes                       | Yes                                |
| **HostLaunch**   | Command line arguments and environment variables          | No, read-only once filled | No                                 |
| **HostRuntime**  | Changes made while running; the default layer to write to | Yes                       | No                                 |

The layers are listed lowest priority first.

### Profiles Override Everything Below

A Profile is always active, so the Profile layers are the final layers that are persisted, overriding all settings of the system and the HostUser.
`EngineProfile` overriding `HostUser` is intended: choosing a Profile is choosing to override everything outside of it.

This works like the profiles of Firefox, which hold almost all settings:

* Settings are saved to the Profile layers by default.
* The `EngineUser` and `HostUser` layers hold the defaults for all Profiles of the HostUser.
  As they are independent of the Profiles, they also hold settings like which Profile to open.

### Choosing the Profile

The Profile has to be known before its settings layer can be loaded.
The launch may choose it, by a command line argument or an environment variable.
The argument is `--profile <name>` or `--profile=<name>`; the environment variable is named by the Host, if at all, and the argument overrides it.

A Profile that does not exist yet is created on its first use.

Names starting with `:` are selectors instead of names:

* `:last` chooses the Profile the Host ran in last.
  Each Host records it in `hosts/<host>/host-state.json` next to its `HostUser` layer, as the settings cannot be read before the Profile is chosen.
* `:default` chooses the default Profile without needing its name, `default` unless the Engine names another.
  It stays right even where the default differs or `:auto` chooses otherwise.
* `:temp` chooses a new temporary Profile, named `.temp-` and a random part, eg. `.temp-3f9a2c1d`.
  It is never recorded as the last Profile, so `:last` keeps choosing the Profile the Host ran in before.
  On start, a Host removes the temporary Profiles that no HostRuntimeSession runs in, ie. that are not locked.
  The command line option `--clean-profiles=<1|0|true|false>` turns this on or off; it is on by default.
* `:temp:<profile>` chooses a new temporary Profile as a copy of an existing Profile, eg. `:temp:debug`.
  The Profile to copy may also be chosen by a selector: `:temp::last`, `:temp::default` and `:temp::auto` copy the Profile those would choose;
  `:temp::temp` is refused, as there is nothing yet to copy of a temporary Profile that is only being created.
  The copy holds everything but the lock, so its runs continue the sessions of the Profile copied, under the same ids; the Profile copied may be in use meanwhile.
  This is a good way to get a destructible copy of a Profile, eg. to test something or run diagnostics on it without touching the Profile itself.
* `:auto` chooses as if no Profile was given, eg. `--profile :auto` leaves the choice to the environment variable or the default.

The chosen Profile is logged, and CLI Hosts should print it, so scripts running them can tell which Profile was used.

Names starting with `.` are reserved for Profiles of their own kind, eg. temporary ones, so no new Profile may be created by such a name.
This holds for every way of choosing: a `.` Profile that no longer exists is skipped, also when `:last` or `:auto` would choose it.


## One HostRuntimeSession per Profile

A HostRuntimeSession locks its whole Profile while it runs.
The lock is a file the HostRuntimeSession keeps open until it ends; if the process dies, the operating system releases it.

A second HostRuntimeSession asking for a locked Profile, of the same or another Host and in the same or another process, is refused, unless it runs in **read-only mode**:

* It ignores the lock and leaves it to the HostRuntimeSession holding it.
* It copies the Profile into memory once at start: all persisted settings layers are memory-only, and so are the EngineSession and HostSession.
* It never writes anything, and it does not follow changes the other HostRuntimeSession saves later.

So only one HostRuntimeSession writes to a Profile at a time, and its sessions are never shared with another writer.
Read-only mode is also meant for debugging, eg. to look at a Profile without changing it.


## Default Locations

`<engine>`, `<host>` and `<profile>` are the lowercase names of the Engine, the Host and the Profile.

### Windows

| Layer        | Location                                                       |
|--------------|----------------------------------------------------------------|
| HostPackage  | `<folder of the executable>\settings.json`                     |
| EngineSystem | `%ProgramData%\<engine>\settings.json`                         |
| EngineUser   | `%LOCALAPPDATA%\<engine>\settings.json`                        |
| HostSystem   | `%ProgramData%\<engine>\hosts\<host>\settings.json`            |
| HostUser     | `%LOCALAPPDATA%\<engine>\hosts\<host>\settings.json`           |
| EngineProfile | `%LOCALAPPDATA%\<engine>\profiles\<profile>\settings.json`    |
| HostProfile  | `%LOCALAPPDATA%\<engine>\profiles\<profile>\hosts\<host>\settings.json` |

The data of the HostUser stays on the machine and does not roam, as the line between a setting and session state is blurry, eg. for the size of a window.
A Profile keeps its settings, sessions and caches together:
the EngineSession next to the EngineProfile layer, the HostSession next to the HostProfile layer.

### Linux

| Layer        | Location                                                                                        |
|--------------|-------------------------------------------------------------------------------------------------|
| HostPackage  | `<folder of the executable>/settings.json`, or `/usr/share/<engine>/hosts/<host>/settings.json` when installed by a distribution package |
| EngineSystem | `/etc/<engine>/settings.json`                                                                   |
| EngineUser   | `$XDG_DATA_HOME/<engine>/settings.json` (default `~/.local/share/<engine>/`)                     |
| HostSystem   | `/etc/<engine>/hosts/<host>/settings.json`                                                      |
| HostUser     | `$XDG_DATA_HOME/<engine>/hosts/<host>/settings.json`                                            |
| EngineProfile | `$XDG_DATA_HOME/<engine>/profiles/<profile>/settings.json`                                     |
| HostProfile  | `$XDG_DATA_HOME/<engine>/profiles/<profile>/hosts/<host>/settings.json`                         |

As on Windows, a Profile keeps its settings, sessions and caches together:
the EngineSession next to the EngineProfile layer, the HostSession next to the HostProfile layer.

### Permissions

The machine-wide layers are usually read-only for HostUsers that are not administrators:

* On Linux, only root may write to `/etc`.
* On Windows, any user may create folders and files in `%ProgramData%`, but only their creator and administrators may change them.
  An installer should create the Engine's folder with the intended permissions.

### Tenants and Clients

Settings of tenants and Clients will be defined later.
As they differ within a single HostRuntimeSession, they likely need their own resolution per request rather than more layers of the one stack.
