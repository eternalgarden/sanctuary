# setting up

## 1. init

- clone the repository
- `cd` into repository
- run `dotnet restore`
- done

## 2. dependencies

- run the `moon/tools/fetch_godot_cef.sh` script
	- this will download godot-cef binaries (for browser-rendered UI) which are very heavy and make no sense to be tracked by the project itself
- wait for it to download
- done

## 3. baking

- A. browser ui
	- go to the `ui/` directory
	- run `npm run build`
	- done
- B. mesh scattering data
	- open the `gd` script at `res://moon/tools/rebuild_scatter_caches.gd`
	- go to `File » Run` (or press `Ctrl + Shift + X`)
	- look at the output log while the editor opens scenes one after another baking the mesh scattering data untill:
	- `Rebuild scatter caches: done, X scenes`
	- done

## 4. godot editor settings

- indentation settings
	- the idea is you probably won't use godots text editor apart from some minor tweaks and to ensure it doesn't ruin files indentation on your save there
	- `Text Editor » Behavior`
		- `» Indent`
			- Type: `spaces`
			- Size: `4`
		- `» Files`
			- Turn off: `Convert Indent on Save`

# developing
### eris rzeka debugger

- clone rzeka
- go to `~/path/to/rzeka/ui`
- start the dev server with `npm run dev`

# updating

> *Updating any NET nuget package to a newer version*. (including rzeka)
- `dotnet package update <package_names>`


> *Updating godot_cef*
- edit the `moon/tools/fetch_godot_cef.sh` script first
- set the target version in variable `VERSION="v2.1.3"`
- run `gh api repos/dsh0416/godot-cef/releases/tags/v2.1.3 -q '.assets[].digest'` and put the new SHA in the the script
	- same as with `VERSION`
- run the script with `--force` flag:
	- `./moon/tools/fetch_godot_cef.sh --force`