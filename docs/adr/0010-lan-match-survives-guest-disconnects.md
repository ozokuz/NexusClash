# A LAN match survives Guest disconnects

With up to four Sides and any number of Spectators, a LAN match no longer ends when any one connection drops. A Guest who holds a Seat and disconnects counts as surrendering: their Side is Defeated and the match goes on. A Spectator who disconnects changes nothing. Only the Host disconnecting ends the match for everyone, because the Host runs the simulation (ADR 0001). This amends ADR 0001's "play ends if either player disconnects" and the same rule restated in ADR 0007. The LAN session still spans Match setup and consecutive matches.

## Considered Options

- **A Bot takes over the disconnected Seat.** It's friendlier to the remaining players, but a Bot would inherit a half-built base it never planned, and the rule "leaving counts as a surrender" already exists. It could be added later.
- **End the match on any disconnect** (the old rule). It's unreasonable with four players, where one dropped Guest would end the match for three others.

## Consequences

- ADR 0005's fog filter now works per Team: a Guest in a Seat receives what their Team can see. A Spectator receives everything, except a Defeated player whose ally is still playing, who keeps their Team's view.
