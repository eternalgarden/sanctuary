

# adding interaction to an element

- 1. add a `Common.Interaction.Interactable` node as a **direct child** of a `CollisionObject3D` (ie. `StaticBody3D` or `Area3D`)
	- put that collider on physics layer 5 `interactable`
		- otherwise the ray treats it as a wall
	- an object of several parts (a door's frame and handle) is one body with several `CollisionShape3D`s, so it still needs only one `Interactable`
- 2. set `Kind` and `Id` in the inspector (the yellow warning triangle shows what's missing)
	- also:
		- `Actions` (default Use)
		- `Range` (default 3 m)
		- `Kind` is what gets passed in `Blood.Interaction.Interacted` matter
			- kind is a string because an enum would block potential modded new interaction kinds
		- `Id` is used when you need to identify between interactable objects of the same type
			- ie. `Forest.Scrolls.ScrollKeeper` assigns it to every scroll it spawns
- 3.(*optional*) for a self-contained reaction (a door opening, `InteractionHop`): 
	- connect the `Interactable`'s `Used` signal to it in the Node panel » Signals
	- *things that involve other systems (ie. scrolls) don't use the signal*: their forest reacts to `Interacted` matter filtered on its kind
- 4. in game, in Freewalk, pressing `interact_use` keybinding makes `UseRaycaster` cast one ray from the screen centre (`MAX_RANGE` 10 m, blocked by world geometry on layer 1)
	- `Interactable.FindOn()` looks for an `Interactable` among the hit collider's direct children
	- if it allows Use and the hit is within its `Range`, it publishes `Interacted` matter (kind, id, action, hit point) and then emits `Used` on that `Interactable`
