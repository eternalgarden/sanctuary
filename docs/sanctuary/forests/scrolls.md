

# overview

- `ScrollKeeper`
	- spawning of scrolls, holding them and the single point handling interactions with scrolls
- `Scroll`
	- Initialises browser renderer for note ui.
	- Hooks up input and mouse forwarding to the browser.
	- Calculates mouse position from the camera to plane position.
		- [ ] This will be moved from here into a helper framing script.
	- Manages note editing states when interacted with
- `ScrollPlanter`
	- planting and replanting of notes
	- [ ] in future partially replaced with a general-use object planter