# LAN session spans Match setup and consecutive matches

The LAN connection between Host and Guest starts in Match setup and stays open across the matches the two players play together. It ends only when either player leaves to the title menu or disconnects. When a match ends, the Host's *Back to Match setup* brings both players back to Match setup, still connected, so they can rematch without reconnecting. ADR 0001 still applies within a match: if either player disconnects, play ends.

## Considered Options

- **A new session for every match** (the previous behaviour). It's simpler, but every rematch would mean hosting and joining again, and a Guest couldn't watch the Host set up the next match.
