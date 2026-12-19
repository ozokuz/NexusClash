# Host runs the LAN match

The Host alone advances the LAN simulation, including NavMesh movement, and validates orders from both players. A single simulation reuses the solo game rules and avoids requiring matching NavMesh and gameplay outcomes on two machines. This lets two PCs play directly on a local network without a separate server, and play ends if either player disconnects.
