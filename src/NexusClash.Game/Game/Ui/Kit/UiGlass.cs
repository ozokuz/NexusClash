using System;
using System.Collections.Generic;
using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// The blurred ground of the surfaces that a look makes of glass (<see cref="UiPaint.IsGlass"/>). Each Control that draws one has an item of its own behind it with the one
/// material that reads the screen. The engine copies the screen once for each layer that shows such items and not at all without them, so other looks don't pay for it.
/// </summary>
public static class UiGlass
{
    private const string ShaderPath = "res://Game/Ui/Kit/glass.gdshader";

    private static readonly Dictionary<ulong, Ground> _grounds = [];
    private static ShaderMaterial? _material;

    /// <summary>How many Controls have such a ground now.</summary>
    public static int Count => _grounds.Count;

    /// <summary>Puts a ground behind <paramref name="host"/>, which is drawing itself now.</summary>
    public static void PutBehind(CanvasItem host, Rect2 rect)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!_grounds.TryGetValue(host.GetInstanceId(), out Ground? ground))
        {
            _material ??= new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath) };
            ground = new Ground(host, _material);
            _grounds[host.GetInstanceId()] = ground;
        }

        ground.Cover(rect);
    }

    /// <summary>Takes them all away, as the UI gets another look. Whoever needs one in that look draws itself anew and gets it back.</summary>
    public static void Clear()
    {
        foreach (Ground ground in _grounds.Values)
        {
            ground.Free();
        }

        _grounds.Clear();
    }

    private sealed class Ground
    {
        private readonly CanvasItem _host;
        private readonly ulong _id;
        private readonly Rid _item;
        private bool _isFresh;

        public Ground(CanvasItem host, ShaderMaterial material)
        {
            _host = host;
            _id = host.GetInstanceId();
            _item = RenderingServer.CanvasItemCreate();
            RenderingServer.CanvasItemSetParent(_item, host.GetCanvasItem());
            RenderingServer.CanvasItemSetDrawBehindParent(_item, true);
            RenderingServer.CanvasItemSetMaterial(_item, material.GetRid());
            host.Draw += OnDrawn;
            host.TreeExiting += OnGone;
        }

        public void Cover(Rect2 rect)
        {
            RenderingServer.CanvasItemClear(_item);
            RenderingServer.CanvasItemAddRect(_item, rect, Colors.White);
            _isFresh = true;
        }

        public void Free()
        {
            if (GodotObject.IsInstanceValid(_host))
            {
                _host.Draw -= OnDrawn;
                _host.TreeExiting -= OnGone;
            }

            RenderingServer.FreeRid(_item);
        }

        /// <summary>The host has drawn itself. If that was without glass, such as a button that is switched on now, the ground goes.</summary>
        private void OnDrawn()
        {
            if (!_isFresh)
            {
                RenderingServer.CanvasItemClear(_item);
            }

            _isFresh = false;
        }

        private void OnGone()
        {
            Free();
            _grounds.Remove(_id);
        }
    }
}
