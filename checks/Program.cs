using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Daybreak.Checkers;
using Daybreak.Chess;
using Daybreak.Golf;
using Daybreak.Lan;

static void Expect(bool condition, string description)
{
    if (!condition)
        throw new InvalidOperationException(description);
}

static int Square(string name) => (name[1] - '1') * 8 + name[0] - 'a';

static void Play(Match match, params string[] sequence)
{
    foreach (string notation in sequence)
    {
        Move move = match.Legal.Single(m => m.Drop == Kind.None && m.From == Square(notation[..2]) &&
            m.To == Square(notation[2..4]) &&
            (notation.Length == 4 ? m.Promotion == Kind.None : Position.PieceLetter(m.Promotion) == notation[4]));
        Expect(match.Play(move), $"Could not play {notation}.");
    }
}

static long Perft(Position position, int depth) => depth == 0
    ? 1
    : position.LegalMoves().Sum(move => Perft(position.After(move), depth - 1));

Position start = Position.Start(Variant.Standard);
Expect(Perft(start, 4) == 197281, "Starting position legal move count through depth four.");

var mate = new Match(Variant.Standard);
Play(mate, "f2f3", "e7e5", "g2g4", "d8h4");
Expect(mate.Result is { Winner: Side.Black, Reason: "Checkmate" } && mate.Notation[^1] == "Qh4#", "Fool's mate.");
Expect(!mate.Play(new Move(Square("a2"), Square("a3"))), "A finished game rejects further moves.");

var standardCastle = new Match(Variant.Standard);
Play(standardCastle, "g1f3", "g8f6", "e2e3", "e7e6", "f1e2", "f8e7", "e1g1");
Expect(standardCastle.Position[Square("g1")].Kind == Kind.King &&
       standardCastle.Position[Square("f1")].Kind == Kind.Rook &&
       standardCastle.Notation[^1] == "O-O", "Standard castling.");

var enPassant = new Match(Variant.Standard);
Play(enPassant, "e2e4", "a7a6", "e4e5", "d7d5", "e5d6");
Expect(enPassant.Position[Square("d5")].IsEmpty && enPassant.Notation[^1] == "exd6", "En passant capture.");

var repetition = new Match(Variant.Standard);
Play(repetition, "g1f3", "g8f6", "f3g1", "f6g8", "g1f3", "g8f6", "f3g1", "f6g8");
Expect(repetition.Result is { Winner: null, Reason: "Threefold repetition" }, "Threefold repetition.");

var stalemate = new Match(Variant.Standard);
Play(stalemate, "e2e3", "a7a5", "d1h5", "a8a6", "h5a5", "h7h5", "a5c7", "a6h6", "h2h4", "f7f6", "c7d7",
    "e8f7", "d7b7", "d8d3", "b7b8", "d3h7", "b8c8", "f7g6", "c8e6");
Expect(stalemate.Result is { Winner: null, Reason: "Stalemate" }, "Stalemate.");

var patterns = new HashSet<string>();
int swaps = 0;
for (int number = 0; number < 960; number++)
{
    Position random = Position.Start(Variant.Chess960, number);
    Kind[] back = Enumerable.Range(0, 8).Select(file => random[file].Kind).ToArray();
    Expect(patterns.Add(new string(back.Select(Position.PieceLetter).ToArray())), $"Duplicate Chess960 start {number}.");
    int[] bishops = Enumerable.Range(0, 8).Where(file => back[file] == Kind.Bishop).ToArray();
    int king = Array.IndexOf(back, Kind.King);
    Expect(bishops[0] % 2 != bishops[1] % 2 && Array.IndexOf(back, Kind.Rook) < king &&
           king < Array.LastIndexOf(back, Kind.Rook), $"Invalid Chess960 arrangement {number}.");
    Expect(Enumerable.Range(0, 8).All(file => random[file].Kind == random[file + 56].Kind), "Chess960 sides mirror.");
    foreach (Move castle in random.LegalMoves().Where(m => m.IsCastle && m.To == m.CastleRook))
    {
        Position castled = random.After(castle);
        int rookDestination = castle.To % 8 == 6 ? 5 : 3;
        Expect(castled[castle.To].Kind == Kind.King && castled[rookDestination].Kind == Kind.Rook,
            "Overlapping Chess960 castle correctly relocates both pieces.");
        swaps++;
    }
}
Expect(swaps > 0 && Enumerable.Range(0, 8).All(i => start[i] == Position.Start(Variant.Chess960, 518)[i]),
    "Chess960 standard position number and castling coverage.");

int kingStaysNumber = Enumerable.Range(0, 960).First(number =>
{
    Position position = Position.Start(Variant.Chess960, number);
    return position[Square("g1")].Kind == Kind.King && position[Square("h1")].Kind == Kind.Rook &&
           position[Square("f1")].Kind == Kind.Bishop;
});
var kingStays = new Match(Variant.Chess960, startNumber: kingStaysNumber);
Play(kingStays, "e2e3", "a7a6", "f1e2", "a6a5", "g1g1");
Expect(kingStays.Position[Square("g1")].Kind == Kind.King && kingStays.Position[Square("f1")].Kind == Kind.Rook,
    "Chess960 castling works when only the rook changes squares.");

int rookStaysNumber = Enumerable.Range(0, 960).First(number =>
{
    Position position = Position.Start(Variant.Chess960, number);
    return position[Square("e1")].Kind == Kind.King && position[Square("d1")].Kind == Kind.Rook &&
           position[Square("c1")].Kind == Kind.Bishop;
});
var rookStays = new Match(Variant.Chess960, startNumber: rookStaysNumber);
Play(rookStays, "d2d3", "a7a6", "c1d2", "a6a5", "e1c1");
Expect(rookStays.Position[Square("c1")].Kind == Kind.King && rookStays.Position[Square("d1")].Kind == Kind.Rook,
    "Chess960 castling works when only the king changes squares.");

// Chess960 reference positions from Stockfish 19's perft suite.
Expect(Perft(Position.TestChess960Position("rr6/2kpp3/1ppn2p1/p2b1q1p/P4P1P/1PNN2P1/2PP4/1K2R2R b E - 1 20"), 2) == 1438,
    "Chess960 reference count when castling is available later in the move tree.");
Expect(Perft(Position.TestChess960Position("rr6/2kpp3/1ppn2p1/p2b1q1p/P4P1P/1PNN2P1/2PP4/1K2RR2 w E - 0 20"), 3) == 37340,
    "Chess960 reference count for an exposed castling destination.");
Expect(Perft(Position.TestChess960Position("rr6/2kpp3/1ppnb1p1/p4q1p/P4P1P/1PNN2P1/2PP2Q1/1K2RR2 w E - 1 19"), 4) == 2098209,
    "Chess960 reference tree through four plies.");
Expect(!Position.TestChess960Position("4k3/8/8/8/8/8/8/rRK5 w B - 0 1").LegalMoves().Any(m => m.IsCastle),
    "A rook cannot castle away from a stationary king when it would expose check.");
Expect(!Position.TestChess960Position("k4r2/8/8/8/8/8/8/4K2R w H - 0 1").LegalMoves().Any(m => m.IsCastle),
    "The king cannot cross an attacked square while castling.");
Expect(Position.Start(Variant.Chess960, 518).ToFen(0).Contains(" w HAha "), "UCI uses rook-file castling rights in Chess960.");

var house = new Match(Variant.Crazyhouse);
Play(house, "e2e4", "d7d5", "e4d5", "g8f6");
Expect(house.Position.PocketCount(Side.White, Kind.Pawn) == 1, "Captured piece joins the Crazyhouse reserve.");
Expect(house.Legal.Where(m => m.Drop == Kind.Pawn).All(m => m.To / 8 is > 0 and < 7 && house.Position[m.To].IsEmpty),
    "Pawn drops stay off the back ranks and occupied squares.");
Move drop = house.Legal.Single(m => m.Drop == Kind.Pawn && m.To == Square("e4"));
Expect(house.Play(drop) && house.Position[Square("e4")] == new Piece(Kind.Pawn, Side.White) &&
       house.Position.PocketCount(Side.White, Kind.Pawn) == 0 && house.Position.Turn == Side.Black,
    "A drop uses the reserve and ends the turn.");

var promoted = new Match(Variant.Crazyhouse);
Play(promoted, "a2a4", "b7b5", "a4b5", "h7h5", "b5b6", "h5h4", "b6b7", "h4h3", "b7a8N", "c8b7", "g1f3", "b7a8");
Expect(promoted.Position.PocketCount(Side.Black, Kind.Pawn) == 1 &&
       promoted.Position.PocketCount(Side.Black, Kind.Knight) == 0 && promoted.Notation[8] == "bxa8=N",
    "Captured promotion reverts to a pawn.");

var time = new FakeTime();
var timed = new Match(Variant.Standard, new TimeControl(1, 2), time);
time.Advance(4);
Play(timed, "e2e4");
Expect(timed.Remaining(Side.White).TotalSeconds == 58 && timed.Remaining(Side.Black).TotalSeconds == 60,
    "White's move debits elapsed time and credits only White's increment.");
time.Advance(6);
timed.UpdateClock();
Expect(timed.Remaining(Side.Black).TotalSeconds == 54 && timed.Remaining(Side.White).TotalSeconds == 58,
    "Clock switches immediately to Black.");
timed.TogglePause();
time.Advance(40);
timed.UpdateClock();
Expect(timed.Remaining(Side.Black).TotalSeconds == 54 && !timed.CanPlay, "Paused game freezes time and input.");
timed.TogglePause();
time.Advance(54);
Expect(!timed.Play(timed.Legal[0]) && timed.Result is { Winner: Side.White, Reason: "Black ran out of time" },
    "Timeout wins the race against a move submitted after the clock reaches zero.");

var viewerTime = new FakeTime();
var viewer = new Match(Variant.Standard, new TimeControl(1, 0), viewerTime, clockAuthority: false);
viewerTime.Advance(61);
viewer.UpdateClock();
Expect(viewer.Result is null && viewer.Remaining(Side.White) == TimeSpan.Zero, "LAN guest cannot declare a timeout.");
viewer.Synchronize(new ClockState(0, TimeSpan.FromMinutes(1).Ticks), new GameResult(Side.Black, "White ran out of time"));
Expect(viewer.Result is { Winner: Side.Black }, "LAN guest accepts the host's clock result.");

var chainBoard = new Checker[64];
chainBoard[Square("a1")] = chainBoard[Square("c3")] = Checker.RedMan;
chainBoard[Square("d4")] = chainBoard[Square("f6")] = Checker.IvoryMan;
var chain = new CheckersMatch(chainBoard, Team.Red);
Expect(chain.Legal.SequenceEqual(new[] { new CheckersMove(Square("c3"), Square("e5")) }), "A jump is mandatory in checkers.");
Expect(chain.Play(new CheckersMove(Square("c3"), Square("e5"))) && chain.Turn == Team.Red &&
       chain.ContinueFrom == Square("e5"), "A multi-jump stays with the same piece and player.");
Expect(chain.Play(new CheckersMove(Square("e5"), Square("g7"))) && chain.Result is { Winner: Team.Red },
    "Capturing the final opposing piece ends checkers.");

var crownBoard = new Checker[64];
crownBoard[Square("b6")] = Checker.RedMan;
crownBoard[Square("c7")] = crownBoard[Square("e7")] = Checker.IvoryMan;
var crown = new CheckersMatch(crownBoard, Team.Red);
Expect(crown.Play(new CheckersMove(Square("b6"), Square("d8"))) && crown[Square("d8")] == Checker.RedKing &&
       crown.Turn == Team.Ivory && crown.ContinueFrom is null, "Crowning ends a jumping turn in English checkers.");

var computerCheckers = new CheckersMatch();
foreach (CheckersDifficulty difficulty in Enum.GetValues<CheckersDifficulty>())
{
    CheckersMove move = CheckersComputer.Choose(computerCheckers.Fork(), difficulty, CancellationToken.None);
    Expect(computerCheckers.Legal.Contains(move) && computerCheckers.Step == 0, $"Checkers {difficulty} selects a legal move.");
}
var forced = new CheckersMatch(chainBoard, Team.Red);
CheckersMove forcedJump = CheckersComputer.Choose(forced.Fork(), CheckersDifficulty.Hard, CancellationToken.None);
Expect(forcedJump == new CheckersMove(Square("c3"), Square("e5")) && forced.Step == 0,
    "The checkers AI searches a forced jump through its complete capture chain.");

Expect(GolfCourse.Clubs.Count == 10 && GolfCourse.Holes.Count == 3, "Golf exposes ten clubs and three holes.");
Expect(GolfRound.Meter(1.25) == 1 && Math.Abs(GolfRound.Meter(.5) - GolfRound.Meter(2)) < .00001 &&
       GolfRound.Meter(2.5) == 0, "Golf power meter peaks briefly and reverses.");
GolfHole pine = GolfCourse.Holes[0];
Expect(pine.Surface(pine.Tee) == Lie.Fairway && pine.Surface(pine.Pin) == Lie.Green &&
       pine.Surface(new Yard(20, 20)) == Lie.Rough && pine.Surface(new Yard(237, 153)) == Lie.Water &&
       pine.Surface(new Yard(317, 234)) == Lie.Sand && pine.Surface(new Yard(1, 1)) == Lie.OutOfBounds,
    "Golf art areas have distinct playing surfaces.");
GolfShot driver = new(0, 0, 1000);
Expect(GolfRound.Aim(pine, new Wind(12, 0), pine.Tee, driver).X >
       GolfRound.Aim(pine, new Wind(12, 1800), pine.Tee, driver).X, "Wind changes full-power landing distance.");
Expect(GolfRound.Predict(pine, new Wind(15, 0), pine.Pin + new Yard(-10, 0), new GolfShot(9, 0, 333)).Holed,
    "A correctly aligned putt drops in the cup.");
var golf = new GolfRound(467);
var golfGuest = new GolfRound(467);
GolfShot badShot = new(0, 1800, 1000);
Expect(golf.Play(badShot) == golfGuest.Play(badShot) && golf.Score(0, 0) == 2 && golf.Ball(0) == pine.Tee,
    "An out-of-bounds shot adds a penalty and returns to the previous lie.");
for (int turn = 0; !golf.Finished && turn <= 72; turn++)
{
    GolfShot shot = golf.ComputerShot();
    Expect(golf.Play(shot) == golfGuest.Play(shot), "Golf's shared shot and wind yield identical results.");
}
Expect(golf.Finished && golfGuest.Finished && golf.HoleIndex == 2 && golf.Total(0) > 2 &&
       golf.Total(1) > 0, "Golf advances across all holes and records both players' totals.");

using (var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(12)))
{
    foreach (string game in new[] { "chess", "checkers", "golf" })
    {
        var portReady = new TaskCompletionSource<int>();
        string setup = """{"start":518}""";
        Task<LanPeer> hosting = LanPeer.HostAsync(game, 0, "042796", setup, portReady.SetResult, cancellation.Token);
        int port = await portReady.Task.WaitAsync(cancellation.Token);
        try
        {
            var rejected = await LanPeer.JoinAsync(game, IPAddress.Loopback, port, "000000", cancellation.Token);
            rejected.Peer.Dispose();
            throw new Exception("A wrong LAN code was accepted.");
        }
        catch (InvalidDataException) { }
        var joined = await LanPeer.JoinAsync(game, IPAddress.Loopback, port, "042796", cancellation.Token);
        using var guest = joined.Peer;
        using LanPeer host = await hosting;
        Expect(joined.Setup == setup, "LAN setup arrives intact.");
        await guest.SendAsync(LanMessage.Pack("move", new CheckersMove(18, 27)), cancellation.Token);
        LanMessage request = await host.ReceiveAsync(cancellation.Token);
        Expect(request.Kind == "move" && request.Read<CheckersMove>() == new CheckersMove(18, 27),
            "The host reads the guest's game data.");
        await host.SendAsync(LanMessage.Pack("accepted", new ClockState(11, 22)), cancellation.Token);
        LanMessage update = await guest.ReceiveAsync(cancellation.Token);
        Expect(update.Kind == "accepted" && update.Read<ClockState>() == new ClockState(11, 22),
            "The guest receives the authoritative update.");
    }
}

if (args.Contains("--engines"))
{
    using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(3));
    var tactics = new Match(Variant.Standard);
    Play(tactics, "f2f3", "e7e5", "g2g4");
    string standardEngine = await EngineOpponent.PrepareAsync(Variant.Standard, cancellation.Token);
    var full = new ComputerOpponent(3000, Side.White, standardEngine);
    Move mateInOne = await EngineOpponent.ChooseMoveAsync(full, tactics.Position, tactics.Legal, tactics.Notation.Count,
        1000, cancellation.Token, tactics.EnginePosition());
    Expect(tactics.Play(mateInOne) && tactics.Result is { Winner: Side.Black, Reason: "Checkmate" },
        "Full-strength official Stockfish finds the forcing mate with the real move history.");
    foreach ((Variant variant, int rating, Position position) in new[]
    {
        (Variant.Standard, 100, start),
        (Variant.Standard, 3000, standardCastle.Position),
        (Variant.Chess960, 1800, Position.Start(Variant.Chess960, 813)),
        (Variant.Crazyhouse, 1700, house.Position),
        (Variant.Crazyhouse, 3000, promoted.Position)
    })
    {
        string engine = await EngineOpponent.PrepareAsync(variant, cancellation.Token);
        if (args.Contains("--offline"))
            Expect(Path.GetDirectoryName(engine) == Path.Combine(AppContext.BaseDirectory, "engines"),
                "The offline distribution uses its bundled engine executable.");
        Move[] legal = position.LegalMoves();
        Move best = await EngineOpponent.ChooseMoveAsync(new ComputerOpponent(rating, Side.Black, engine), position,
            legal, 0, 225, cancellation.Token);
        Expect(legal.Contains(best), $"Engine returned a legal {variant} move at {rating}.");
        Console.WriteLine($"{EngineOpponent.Name(variant)} {variant} {rating}: {position.ToUci(best)}");
    }
}

Console.WriteLine("Passed chess rules, reference Chess960 positions, clocks, checkers AI, golf rounds, and LAN pairing and game data.");

file sealed class FakeTime : TimeProvider
{
    private long ticks;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => ticks;
    public void Advance(int seconds) => ticks += TimeSpan.FromSeconds(seconds).Ticks;
}
