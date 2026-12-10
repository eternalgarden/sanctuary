
 > todo
- [ ] enforce rules with NetArchTest 

# filesystem

> *Five folders at the root directory.*

- 🛠️ (1.) addons
	- godot addons
- 🌏 (2.) earth
	- **external game art assets**:
		- levels (entire 3d scenes)
		- models (3d assets/packs)
			- nature
			- props
			- ...
		- sounds
		- textures
- 🧚🏻‍♀️ (3.) fillory
	- **project programming and game wiring**
	- see [[#fillory]] below
- 🌒 (4.) moon
	- **first-party shared assets**:
		- levels
		- models
		- sounds
		- textures
	- shaders
	- tools
		- *python/bash scripts etc*.
	- vfx
		- notes:
			- textures: *don't put any vfx-related textures here, if they come from outside they need attribution and be placed in earth, otherwise if they were made for sanctuary then they go to `moon/assets/textures/vfx/...`*
			- scripts: you can put trivial C# scripts within those effects in `Sanctuary.Vfx.X` namespace, but as soon as they need access to `rzeka` they become a forest or a fairy and need to be moved to `fillory/`
		- example contents:
			- flickering_light
				- will contain godot-specific particle systems and scenes
			- ball_of_fire
- ⏳ (5.) sandbox
	- *your research goes here, it is exampt from NatArchTest*
	- after you complete your work remove it from sandbox.
	- use `Sanctuary.Sandbox` namespace

# fillory

## directory structure

- common `Sanctuary.Common`
	- *references **no one** in fillory*
		- no other fillory layer (no blood, forest or fairies)
			- this means once its code references even a single matter type it already no longer belongs here, but to the forest
		- external library references are fine: Godot, Rx, Microsoft.Extensions.DependencyInjection and the `rzeka` library itself
	- example contents:
		- serializers `Sanctuary.Common.Serializers`
		- extensions `Sanctuary.Common.Extensions`
		- math `Sanctuary.Common.Math`
		- reactive `Sanctuary.Common.Reactive` – generic Rx/rzeka helpers
		- injection `Sanctuary.Common.Injection` – the DI layer on Microsoft.Extensions.DependencyInjection (see `docs/sanctuary/development/zenject_migration.md`)
		- utility `Sanctuary.Common.Utility`
- editor `Sanctuary.Editor`
- forest `Sanctuary.Forest` (see [[#component structure]])
	- a forest is many independent things sharing a single environment, each component is a tree, they communicate through a shared root system which takes its nutrients from water, this is `rzeka`
	- **allowed to reference**: `common, fairies and matter, never each other`
	- **one namespace per forest**: `Sanctuary.Forest.<Forest>` for every file, whatever 
		- ie. `fillory/forest/input_arbiter/…` » `Sanctuary.Forest.InputArbiter`
		- this means no nested namespaces like `.InputArbiter.Settings`
			- it is okay because no one else is supposed to access another forest directly, communication goes through the river
			- this way seeing any `Sanctuary.Forest` in a `using` (or a qualified name) in fillory shows explicitly a breach of this rule
			- we lose the readibility of "which corner of the forest does this file use", but forests are meant to be kept small, so this is acceptable
		- checked by `tests/Sanctuary.Tests/ForestNamespaceTests.cs`
	- example contents:
		- portals `Sanctuary.Forest.Portals
		- inventory `Sanctuary.Forest.Inventory`
		- post_processing `Sanctuary.Forest.PostProcessing`
		- welcoming_screen `Sanctuary.Forest.WelcomingScreen`
- fairies `Sanctuary.Fairies`
	- **allowed to reference**: `common, matter and other fairies' public interfaces - acyclically`. never `forest, never anyones .Internal`*
	- **fairy or forest?** 
		- rule of thumb: **exposes an interface? fairy spotted.**
		- a module is a `fairy` if it must expose a synchronously-queried interface that other modules depend on in runtime. 
		- an example is very densely accessed information like player position or raycasting because it would totally pollute rzeka otherwise.
		- this means a fairy is the only being that *can bypass rzeka*.
		- **not a reason to be a fairy:** needing to share a helper or a command API. A command can travel as matter, and shared code that speaks rzeka goes to `common`. Keep the fairy list short, with every entry earning its bypass.
	- example contents:
		- data `Sanctuary.Fairies.Data`
			- exposing: `ILibraryFairy 
		- interaction `Sanctuary.Fairies.Interaction`
			- exposing: `IRaycasterFairy`
		- player `Sanctuary.Fairies.Player`
			- exposing: `IPlayerLocatorFairy`
- blood `Sanctuary.Blood`
	- rzeka's *matter* is the bloodsystem of the entire organism, hence *blood*
	- **allowed to reference**: `common and other blood`. 
		- never `forest or fairies`: 
			- matter is the contract between them, so it can't lean on either side
		- from `common`: 
			- only plain data (enums, records like `InteractionActions`, `ScrollFrame`), never services
		- from `blood`:
			- acyclically
	- subdirectories of fairies and forest are flattened in `blood`
	- holds matter and the plain data it carries 
		- records, enums, pure reducers like `FilloryLoadInfo.WithStep`
		- no helpers that act on the river – those go to `common`
	- examples:
		- portals `Sanctuary.Blood.Portals`
		- data `Sanctuary.Blood.Data`
		- player `Sanctuary.Blood.Player`

## component structure

### 📜 Forest structure

- portals `Sanctuary.Forest.Portals
	- all scripts go here
		- you can put them in whatever subfolders make sense for you.
		- but!
		- if you have a temptation to add `internal/` subdirectory or use `Sanctuary.Forest.Portals.Internal` you should already spot some 🔥, because **every single forest is fully "internal"**, it only communicates with others through rzeka. only fairies bypass rzeka.
			- this rule might be only broken by `Common` in rare cases when something there becomes complicated enough to hide its own implementation.
	- `game/`
		- special, optional folder for all godot `game assets` related to this forest - scenes, materials etc., no actual art assets!

### 🧚🏻‍♀️ Fairy structure 

> On example of a *Player* fairy.

- player `Sanctuary.Fairies.Player`
	1. `public interfaces and enums used in those interfaces`
	2. `internal/` 
		- subdirectory (`Sanctuary.Fairies.Player.Internal`)
		- actual implementation of data fairy
	3. `game/`
		- like in forest


