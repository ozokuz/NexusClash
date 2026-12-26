using System.Collections.Generic;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Offers;

/// <summary>
/// Places that one Side keeps in its Shelters for the people of another, from the yes until the Storm is over. Afterwards it says for a
/// while which of them are still on their way home.
/// </summary>
internal sealed class LodgingState
{
    private EntityId _id;
    private SideId _host;
    private SideId _guest;
    private long _until;
    private bool _isPaid;
    private int _promised;
    private readonly List<(EntityId Building, int Places)> _rooms = [];
    private readonly List<EntityId> _leaving = [];

    internal LodgingState()
    {
    }

    public LodgingState(EntityId id, SideId host, SideId guest, IEnumerable<(EntityId Building, int Places)> rooms)
    {
        (_id, _host, _guest) = (id, host, guest);
        _rooms.AddRange(rooms);
        _promised = Places;
    }

    public EntityId Id => _id;
    public SideId Host => _host;
    public SideId Guest => _guest;

    /// <summary>Where the places are. A building the Host loses takes its places with it.</summary>
    public List<(EntityId Building, int Places)> Rooms => _rooms;

    /// <summary>Who was inside when it ended, or came out before, the last to do so at the end.</summary>
    public IReadOnlyList<EntityId> Leaving => _leaving;

    /// <summary><paramref name="unit"/> comes out and is left in peace. No more are than were promised a place, or a Side could walk an army through a few of them: whoever has been out longest gives way.</summary>
    public void LetGo(EntityId unit)
    {
        _leaving.Remove(unit);
        _leaving.Add(unit);
        if (_leaving.Count > _promised)
        {
            _leaving.RemoveAt(0);
        }
    }

    /// <summary><paramref name="unit"/> isn't left in peace any longer.</summary>
    public void Forfeit(EntityId unit) => _leaving.Remove(unit);

    /// <summary>The tick until which those are left in peace; 0 while it lasts, and they are for all of that.</summary>
    public long Until { get => _until; set => _until = value; }

    /// <summary>True once all Goods it was given for have been brought.</summary>
    public bool IsPaid { get => _isPaid; set => _isPaid = value; }

    public bool IsOver => _until > 0;

    public SideId OtherThan(SideId side) => side == _host ? _guest : _host;

    public int PlacesIn(EntityId building)
    {
        int places = 0;
        foreach ((EntityId room, int count) in _rooms)
        {
            places += room == building ? count : 0;
        }

        return places;
    }

    public int Places
    {
        get
        {
            int places = 0;
            foreach ((_, int count) in _rooms)
            {
                places += count;
            }

            return places;
        }
    }

    public void Walk(IStateWalker walker)
    {
        _id = CartState.WalkId(walker, _id);
        _host = DealState.WalkSide(walker, _host);
        _guest = DealState.WalkSide(walker, _guest);
        walker.Walk(ref _until);
        walker.Walk(ref _isPaid);
        walker.Walk(ref _promised);
        Match.WalkList(walker, _rooms, room =>
        {
            EntityId building = CartState.WalkId(walker, room.Building);
            walker.Walk(ref room.Places);
            return (building, room.Places);
        });
        Match.WalkList(walker, _leaving, unit => CartState.WalkId(walker, unit));
    }
}
