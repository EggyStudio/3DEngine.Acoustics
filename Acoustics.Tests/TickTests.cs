using System.Diagnostics;
using System.Numerics;
using Materials;
using Xunit;
using Xunit.Abstractions;

namespace Acoustics.Tests;

public sealed class TickTests(ITestOutputHelper output)
{
    private const int Plaster = 1;
    private static readonly Vector3 Hear = new(-1.2f, -0.3f, 0.9f);

    private static AcousticSurfaces Plain(float absorption = 0.1f)
    {
        var surfaces = new AcousticSurfaces();
        surfaces.Set(Plaster, new AcousticSurface(
            BandValues.Uniform(absorption), BandValues.Uniform(40f), 0.2f, 0f, 0.3f, 0f));
        return surfaces;
    }

    private static Listener Ears(Vector3 at) => new(at, Vector3.UnitX, Vector3.UnitY, Vector3.Zero);

    private static SoundSource At(int id, Vector3 position) => new(id, position, Vector3.Zero);

    private static QuadWorld Hall(float half = 4f) =>
        QuadWorld.Box(Vector3.Zero, new Vector3(half, half * 0.6f, half * 0.8f), Plaster);

    private static float Direct(Propagation propagation, int id) =>
        propagation.Find(id)!.Paths.ToArray().First(path => path.Kind != PathKind.Reflected).Length;

    private static float[] Echoes(Propagation propagation, int id) =>
        propagation.Find(id)!.Paths.ToArray().Where(path => path.Kind == PathKind.Reflected)
            .Select(path => path.Length).Order().ToArray();

    [Fact]
    public void A_Source_Keeps_Its_Answer_Between_Ticks()
    {
        var propagation = new Propagation(Plain());
        var world = Hall();
        propagation.Update(world, Ears(Hear), [At(1, new Vector3(1f, 0f, 0f))], 0.016f);
        var first = Direct(propagation, 1);

        for (var frame = 1; frame < 4; frame++)
        {
            propagation.Update(world, Ears(Hear), [At(1, new Vector3(2.5f, 0f, 0f))], 0.016f);
            Assert.Equal(first, Direct(propagation, 1));
            Assert.Equal(0, propagation.Cost.Sources);
        }

        propagation.Update(world, Ears(Hear), [At(1, new Vector3(2.5f, 0f, 0f))], 0.016f);
        Assert.NotEqual(first, Direct(propagation, 1));
        Assert.Equal(Vector3.Distance(Hear, new Vector3(2.5f, 0f, 0f)), Direct(propagation, 1), 1e-3f);
    }

    [Fact]
    public void The_Fan_Is_Cast_On_A_Tick_And_The_Room_In_Slices_Of_Sixteen()
    {
        var propagation = new Propagation(Plain());
        var world = Hall();
        var rooms = new List<int>();
        for (var frame = 0; frame < 4 * 18; frame++)
        {
            propagation.Update(world, Ears(Hear), [At(1, new Vector3(1f, 0f, 0f))], 0.016f);
            var cost = propagation.Cost;
            Assert.Equal(frame % 4 == 0 ? propagation.FanRays : 0, cost.Fan);
            rooms.Add(cost.Room);
        }

        // The first tick traces the whole room so there is one to hear. Every tick after it adds a
        // sixteenth, counted in casts, so none pays more than a tenth of the first.
        var slices = Enumerable.Range(1, 16).Select(tick => rooms[tick * 4]).ToArray();
        Assert.True(rooms[0] > 0);
        Assert.All(slices, slice => Assert.InRange(slice, rooms[0] / 32, rooms[0] / 10));
        Assert.InRange(slices.Sum(), rooms[0] * 0.8, rooms[0] * 1.2);
        Assert.All(rooms.Where((_, frame) => frame % 4 != 0), room => Assert.Equal(0, room));
    }

    [Fact]
    public void The_Sixteen_Slices_Add_Up_To_The_Room_That_One_Whole_Trace_Gives()
    {
        var whole = new Propagation(Plain()) { RoomTicks = 1 };
        var sliced = new Propagation(Plain()) { RoomTicks = 16 };
        var world = Hall();
        for (var frame = 0; frame < 4 * 18; frame++)
        {
            whole.Update(world, Ears(Hear), [], 0.016f);
            sliced.Update(world, Ears(Hear), [], 0.016f);
        }

        // The same rays, in another order of summing, so the figures agree to rounding.
        Assert.True(whole.Room.Volume > 0f);
        Assert.Equal(whole.Room.Volume, sliced.Room.Volume, 3);
        Assert.Equal(whole.Room.MeanFreePath, sliced.Room.MeanFreePath, 3);
        Assert.Equal(whole.Room.PreDelay, sliced.Room.PreDelay, 4);
        for (var band = 0; band < Materials.BandValues.Count; band++)
        {
            Assert.Equal(whole.Room.DecayTime[band], sliced.Room.DecayTime[band], 3);
            Assert.Equal(whole.Room.Level[band], sliced.Room.Level[band], 3);
        }
    }

    [Fact]
    public void The_Room_Keeps_Its_Volume_Until_The_Tick_That_Traces_It()
    {
        var propagation = new Propagation(Plain()) { TickFrames = 1 };
        propagation.Update(Hall(3f), Ears(Vector3.Zero), [], 0.016f);
        var small = propagation.Room.Volume;

        var big = Hall(6f);
        for (var frame = 1; frame < 16; frame++)
        {
            propagation.Update(big, Ears(Vector3.Zero), [], 0.016f);
            Assert.Equal(small, propagation.Room.Volume);
        }

        propagation.Update(big, Ears(Vector3.Zero), [], 0.016f);
        Assert.True(propagation.Room.Volume > 6f * small);
    }

    [Fact]
    public void A_Source_Over_Its_Turn_Keeps_Its_Last_Answer()
    {
        var propagation = new Propagation(Plain()) { TickFrames = 1, RayBudget = 1 };
        var world = Hall();
        var sources = Enumerable.Range(1, 3).Select(id => At(id, new Vector3(id, 0f, 0.5f))).ToArray();

        propagation.Update(world, Ears(Hear), sources, 0.016f);
        Assert.Equal(1, propagation.Cost.Served);
        Assert.Equal(2, propagation.Cost.Waiting);
        Assert.Equal(1, sources.Count(source => propagation.Find(source.Id)!.Paths.Length > 0));

        propagation.Update(world, Ears(Hear), sources, 0.016f);
        propagation.Update(world, Ears(Hear), sources, 0.016f);
        Assert.All(sources, source => Assert.True(propagation.Find(source.Id)!.Paths.Length > 0));
    }

    [Fact]
    public void The_Loudest_Source_Is_Served_First()
    {
        var propagation = new Propagation(Plain()) { TickFrames = 1, RayBudget = 1 };
        propagation.Update(Hall(), Ears(Hear),
            [At(1, new Vector3(3f, 0f, 0f)), At(2, new Vector3(-1f, 0f, 0.9f)), At(3, new Vector3(2f, 1f, 0f))],
            0.016f);
        Assert.True(propagation.Find(2)!.Paths.Length > 0);
        Assert.Equal(0, propagation.Find(1)!.Paths.Length);
        Assert.Equal(0, propagation.Find(3)!.Paths.Length);
    }

    [Fact]
    public void The_Source_That_Moved_Is_Served_Before_The_One_That_Did_Not()
    {
        var propagation = new Propagation(Plain()) { TickFrames = 1, RayBudget = 1 };
        var world = Hall(40f);
        var still = At(1, new Vector3(3f, 0f, 0f));
        var mover = At(2, new Vector3(-3f, 0f, 0f));
        for (var frame = 0; frame < 2; frame++)
            propagation.Update(world, Ears(Vector3.Zero), [still, mover], 0.016f);
        var before = Direct(propagation, 1);

        mover = At(2, new Vector3(-3f, 0f, 10f));
        propagation.Update(world, Ears(Vector3.Zero), [still, mover], 0.016f);
        Assert.Equal(Vector3.Distance(Vector3.Zero, mover.Position), Direct(propagation, 2), 1e-3f);
        Assert.Equal(before, Direct(propagation, 1));
    }

    [Fact]
    public void A_Source_That_Waits_Is_Served_In_The_End()
    {
        var propagation = new Propagation(Plain()) { TickFrames = 1, RayBudget = 1, RoomRays = 0 };
        var world = Hall(40f);
        var near = At(1, new Vector3(1f, 0f, 0f));
        var far = At(2, new Vector3(30f, 0f, 0f));
        propagation.Update(world, Ears(Vector3.Zero), [near, far], 0.016f);
        propagation.Update(world, Ears(Vector3.Zero), [near, far], 0.016f);

        far = At(2, new Vector3(30f, 0f, 1f));
        var served = false;
        for (var frame = 0; frame < 200 && !served; frame++)
        {
            propagation.Update(world, Ears(Vector3.Zero), [near, far], 0.016f);
            served = Math.Abs(Direct(propagation, 2) - Vector3.Distance(Vector3.Zero, far.Position)) < 1e-3f;
        }

        Assert.True(served);
    }

    [Fact]
    public void A_Source_Past_Its_Distance_Costs_No_Ray()
    {
        var propagation = new Propagation(Plain()) { TickFrames = 1, RayBudget = 1 };
        var silent = new SoundSource(1, new Vector3(3f, 0f, 0f), Vector3.Zero, 0f, 2f);
        propagation.Update(Hall(), Ears(Hear), [silent], 0.016f);
        Assert.Equal(0, propagation.Cost.Sources);
        Assert.Equal(0, propagation.Cost.Waiting);
        Assert.NotNull(propagation.Find(1));
    }

    [Fact]
    public void Echoes_Are_Kept_Within_Five_Centimeters_And_Found_Again_Past_Them()
    {
        var propagation = new Propagation(Plain()) { TickFrames = 1, EchoOrder = 1 };
        var world = Hall();
        var place = new Vector3(0.8f, 0.7f, -1.3f);
        propagation.Update(world, Ears(Hear), [At(1, place)], 0.016f);
        var first = Echoes(propagation, 1);
        var rays = propagation.Cost.Sources;
        Assert.Equal(6, first.Length);

        propagation.Update(world, Ears(Hear), [At(1, place + new Vector3(0f, 0.03f, 0f))], 0.016f);
        Assert.Equal(first, Echoes(propagation, 1));
        Assert.True(propagation.Cost.Sources < rays);

        propagation.Update(world, Ears(Hear), [At(1, place + new Vector3(0f, 0.1f, 0f))], 0.016f);
        Assert.NotEqual(first, Echoes(propagation, 1));
    }

    [Fact]
    public void Echoes_Are_Found_Again_Where_The_Line_Has_Turned_Two_Degrees()
    {
        var propagation = new Propagation(Plain()) { TickFrames = 1, EchoOrder = 1 };
        var world = Hall();
        var ears = Ears(new Vector3(0f, 0f, 0f));
        propagation.Update(world, ears, [At(1, new Vector3(0.5f, 0f, 0f))], 0.016f);
        var first = Echoes(propagation, 1);

        // Four centimeters is under the move, and at half a meter it turns the line by 4.6 degrees.
        propagation.Update(world, ears, [At(1, new Vector3(0.5f, 0.04f, 0f))], 0.016f);
        Assert.NotEqual(first, Echoes(propagation, 1));
    }

    [Fact]
    public void A_Wall_That_Appears_Gives_Its_Echo_At_The_Next_Update()
    {
        var propagation = new Propagation(Plain()) { TickFrames = 1, EchoOrder = 1 };
        var ears = Ears(Vector3.Zero);
        var source = At(1, new Vector3(1f, 0.3f, 0.2f));
        propagation.Update(Hall(), ears, [source], 0.016f);
        var before = Echoes(propagation, 1);

        // The new wall hides the far one from the listener's line to its image, so the count stays
        // and the nearer wall's image takes the place of the far wall's.
        var walled = Hall().AddQuad(new Vector3(2.5f, 0f, 0f), -Vector3.UnitX, Vector3.UnitY,
            Vector3.UnitZ, 2f, 2f, Plaster);
        propagation.Update(walled, ears, [source], 0.016f);
        var image = Vector3.Distance(Vector3.Zero, new Vector3(4f, 0.3f, 0.2f));
        Assert.DoesNotContain(before, length => Math.Abs(length - image) < 1e-3f);
        Assert.Contains(Echoes(propagation, 1), length => Math.Abs(length - image) < 1e-3f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65)]
    public void The_Ticks_Are_Held_To_Their_Ranges_For_TickFrames(int value) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Propagation(Plain()) { TickFrames = value });

    [Fact]
    public void The_Other_Settings_Are_Held_To_Their_Ranges()
    {
        var propagation = new Propagation(Plain());
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.RayBudget = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.RoomTicks = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.RoomTicks = 1025);
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.EchoMove = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => propagation.EchoTurn = float.NaN);
        Assert.Equal(4, propagation.TickFrames);
        Assert.Equal(1024, propagation.RayBudget);
        Assert.Equal(16, propagation.RoomTicks);
        Assert.Equal(0.05f, propagation.EchoMove);
        Assert.Equal(2f, propagation.EchoTurn);
    }

    [Fact]
    public void A_Hall_Of_Sources_Costs_About_The_Budget_And_Not_The_Count()
    {
        var world = Hall(20f);
        var sources = Enumerable.Range(0, 64)
            .Select(i => At(i, new Vector3(-15f + i % 8 * 4f, -3f + i / 8 * 0.8f, -6f + i % 5 * 3f))).ToArray();
        var propagation = new Propagation(Plain());
        var worst = 0;
        for (var frame = 0; frame < 64; frame++)
        {
            propagation.Update(world, Ears(Vector3.Zero), sources, 0.016f);
            worst = Math.Max(worst, propagation.Cost.Sources);
        }

        // A source is traced whole, so an update passes the budget by at most the cost of one.
        output.WriteLine($"Worst update spent {worst} rays on sources against a budget of 1024.");
        Assert.True(worst < 1024 + 300);
        Assert.All(sources, source => Assert.True(propagation.Find(source.Id)!.Paths.Length > 0));
    }

    [Fact]
    public void Benchmark_Of_Each_Part()
    {
        var world = Hall(20f);
        var sources = Enumerable.Range(0, 32)
            .Select(i => At(i, new Vector3(-15f + i % 8 * 4f, -3f + i / 8 * 1.5f, -6f + i % 5 * 3f))).ToArray();

        // The first update, which has everything to find, and the mean of the updates after it.
        (int ColdRays, double ColdMs, int Rays, double Ms) Time(Propagation propagation,
            IReadOnlyList<SoundSource> given, int updates, Func<UpdateCost, int> cost)
        {
            var watch = Stopwatch.StartNew();
            propagation.Update(world, Ears(Vector3.Zero), given, 0.016f);
            var coldMs = watch.Elapsed.TotalMilliseconds;
            var coldRays = cost(propagation.Cost);
            watch.Restart();
            var total = 0;
            for (var i = 0; i < updates; i++)
            {
                propagation.Update(world, Ears(Vector3.Zero), given, 0.016f);
                total += cost(propagation.Cost);
            }

            var count = Math.Max(updates, 1);
            return (coldRays, coldMs, total / count, watch.Elapsed.TotalMilliseconds / count);
        }

        var fan = Time(new Propagation(Plain()) { TickFrames = 1, RoomRays = 0 }, [], 50, c => c.Fan);
        var room = Time(new Propagation(Plain()) { TickFrames = 1, RoomTicks = 1, EchoOrder = 0 }, [], 20, c => c.Room);
        var cold = Time(new Propagation(Plain()) { TickFrames = 1, RayBudget = int.MaxValue, RoomRays = 0 }, sources, 0, c => c.Sources);
        var steady = Time(new Propagation(Plain()) { TickFrames = 1, RoomRays = 0 }, sources, 50, c => c.Sources);

        // The room in slices of sixteen, the first tick that traces it whole left out, and the
        // slowest of the ticks after it.
        var sliced = new Propagation(Plain()) { TickFrames = 1, EchoOrder = 0 };
        sliced.Update(world, Ears(Vector3.Zero), [], 0.016f);
        var slowest = 0.0;
        for (var i = 0; i < 64; i++)
        {
            var watch = Stopwatch.StartNew();
            sliced.Update(world, Ears(Vector3.Zero), [], 0.016f);
            slowest = Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
        }

        output.WriteLine($"fan {fan.Rays} rays {fan.Ms:F2} ms; room {room.Rays} rays {room.Ms:F1} ms; "
            + $"room in sixteen slices, slowest tick {slowest:F1} ms; "
            + $"32 sources found at once {cold.ColdRays} rays {cold.ColdMs:F1} ms; "
            + $"32 sources at a budget of 1024 {steady.Rays} rays {steady.Ms:F2} ms an update");
        Assert.Equal(128, fan.Rays);
        Assert.True(room.Rays > 0);
        Assert.True(cold.ColdRays > 0);
    }
}
