---
status: accepted
---

# A neutral people is a list of wishes and gifts, and a story of Map events belongs to the match

The neutral peoples of Long Combined ([map events](../ideas/modes/map-events.md#neutral-peoples)) want very different things: Goods, darkness, quiet, a lawsuit, an audience. And #135 brings more of them. The chains of events need something that lives longer than one **Map event** and survives whoever began it.

**A people is data.** `NeutralPeopleRecord` holds a settlement, a few **wishes** and a few **gifts**. A wish (`PeopleWish`) knows how far a Side is with it (`ProgressOf`) and what the people makes of it when the Weather cycle is over (`Judge`: met, unmet or insulted). A gift (`PeopleGift`) is only numbers; the one rule it changes asks for its kind with `Match.GiftOf<T>`. Nothing asks which people it is, and all peoples share one way to like, to forget and to bear a grudge (`Match.Peoples.cs`). So a new people is a Resource, and at most one new wish or gift.

**They judge once, when the cycle ends.** The world counts as it is then, except for what can't be put right: an attack, and a false complaint. So a player always knows until when, and one check a cycle costs nothing.

**A settlement is an ordinary neutral building on an Event ground.** It has HP, and an attack is an ordinary attack. It can't be destroyed: at 1 HP it is robbed, once. An attack costs Renown and the liking of *all* peoples, by one method that every kind of damage goes through. The effect `OffendPeoples`, such as for robbing a king, gives every people the same grudge without an attack, and costs no Renown by itself.

**When nobody helps, everybody stays away.** The event effect `KeepVisitorsAway` stops new Map events and the gifts of every people for some Weather cycles. It is one state of the match, and a rule asks for a gift through `Match.GiftOf<T>` or `Match.GiftFrom<T>`, which know it, never through `PeopleState.Gift<T>`. What was begun before goes on: people who sit between two armies stay as long as they said, and a ferryman puts down what is aboard. The favours of an envoy were paid for and go on too.

**What a Side did is written down in one place.** `NoteOffence` hears of every robbery, broken promise and jammed machine, wherever it happens, and only a people that hears complaints keeps it. A verdict therefore never guesses.

**What a player says to a people is an Order that existed.** Goods come by `DeliverToEvent` and `CartsToEvent`, everything else by `ChooseAtEvent`, with the people's id where an event's would be.

**An envoy is a Worker at work, not a new kind of Unit.** It has an errand like a hauler and an activity like a guest, so any Order calls it home and its death ends it. What it does for its Side is one number, `PeopleState.StandingOf`, that only the choice of the flag reads. The liking itself stays what the Side earned. A favour is asked for by the rule it changes, like a gift.

**Renown wins beside the mode's own Victory condition.** `RenownVictory` is a second rule that ends the match when a Side had enough Renown, and more than every rival, for whole Weather cycles. It is there only when the match has peoples and the Host wants it, so other modes are judged as before.

**A story is state of the match, not of an event.** `StoryRules` makes a `Story`, which is called into being by the Call of its first event and turned by the Close of each. It says which event is next and hands its own knowledge to that event's contest (`IEventHost.StoryAs<T>`). The later steps are no cards of the **Deck**: they take the place of the next card when it is their turn, and come last when the deck runs out. `Story.Leave` tells it that a Side is out, and each story has an ending without an owner.

**What a story knows and players don't, it keeps.** A view has its notes (which event, what was done, by whom) and what lies on the ground. The Heir is real or not from the start, and only the Story knows. A clue goes into the view of the one Side whose Worker was there, and of nobody who watches.

**What a story does between its events is a rule that asks the story.** Taxes, rent, a guest at the table, plots nobody may build on and Workers who are away last for cycles, not for one event. The rule they change asks the `Story`, as a rule asks a people for its gift. So the match has no list of stories, and a story that is over changes nothing.

We rejected a small script for each people, with free access to the match: six of them would have been six ways to forget the Keyframe. We also rejected making the wishes Map events of their own, as a match has one event at a time and a wish is there in every cycle.

## Consequences

- With neutral peoples switched off in Match setup, Map and match are the same as before there were any, byte for byte.
- A people that wants a Good nobody has, or lives in another world, isn't drawn.
- A wish that has to look at the world while a cycle runs needs state of its own on `PeopleState`, as the court, the truce and the circus have.
- A story takes one card's place in the Deck, and a match has one at most.
- A mode decides how often it tells a story and until which card one may begin. A match too short for all three steps has none, since half a tale is worse than none.
