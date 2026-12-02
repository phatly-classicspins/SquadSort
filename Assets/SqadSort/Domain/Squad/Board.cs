using System;
using System.Collections.Generic;
using ClassicSpins.PrototypeFramework.Domain;

namespace Game.Domain
{
    /// <summary>
    /// The rules core of one level (GDD §2.2b / §2.3). The player picks a group, then where it goes
    /// (<see cref="MoveTubeToTube"/>, <see cref="MoveTubeToPlaza"/>, <see cref="MovePlazaToTube"/>);
    /// <see cref="TapTube"/> / <see cref="TapPlaza"/> pick the destination themselves (the solver's moves). Pure and deterministic: randomness only enters through
    /// <see cref="Shuffle"/>'s <see cref="IRandom"/>, and nothing here reads time.
    /// </summary>
    public sealed class Board
    {
        /// <summary>Buddies per squad — a tube of this many same-colour buddies completes.</summary>
        public const int SquadSize = 4;

        private List<Tube> _tubes;
        private List<PlazaCell> _plaza;
        private readonly GridPos? _spareMouth;
        private readonly TubeDirection _spareDirection;
        private readonly bool _outOfSpaceOnFullPlaza;

        public Board(LevelDefinition level, bool outOfSpaceOnFullPlaza = true)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            _outOfSpaceOnFullPlaza = outOfSpaceOnFullPlaza;
            _spareMouth = level.SpareMouth;
            _spareDirection = level.SpareDirection;
            Difficulty = level.Difficulty;

            int nextId = 0;
            _tubes = new List<Tube>(level.Tubes.Count + 1);
            foreach (TubeSpec spec in level.Tubes)
            {
                var tube = new Tube(_tubes.Count, spec.Mouth, spec.Direction, spec.Capacity, spec.HouseColor, isSpare: false, spec.Ice, spec.Blocked);
                foreach (BuddySpec b in spec.Contents) tube.Push(new Buddy(nextId++, b.Color, b.Hidden));
                _tubes.Add(tube);
            }

            _plaza = new List<PlazaCell>(level.PlazaCells.Count);
            foreach (GridPos pos in level.PlazaCells) _plaza.Add(new PlazaCell(_plaza.Count, pos));
            foreach (PlazaBuddySpec p in level.PlazaBuddies)
            {
                PlazaCell cell = _plaza.Find(c => c.Pos.Equals(p.Cell));
                if (cell == null) throw new ArgumentException($"Plaza buddy at {p.Cell} is not on a plaza cell.");
                cell.Occupant = new Buddy(nextId++, p.Buddy.Color, hidden: false);
            }

            RevealTops(null);
            State = BoardState.Playing;
        }

        public LevelDifficulty Difficulty { get; }
        public BoardState State { get; private set; }
        public IReadOnlyList<Tube> Tubes => _tubes;
        public IReadOnlyList<PlazaCell> Plaza => _plaza;
        public bool CanAddSpareTube => _spareMouth.HasValue && !_tubes.Exists(t => t.IsSpare);
        /// <summary>Where the spare tube would stand (mouth cell), while it can still be added; null otherwise.</summary>
        public GridPos? SpareMouth => CanAddSpareTube ? _spareMouth : null;
        /// <summary>The spare tube's direction, from its mouth toward the closed end.</summary>
        public TubeDirection SpareDirection => _spareDirection;
        public int PlazaFree => _plaza.FindAll(c => c.IsFree).Count;

        // ------------------------------------------------------------------ actions

        /// <summary>Tap a buddy in a tube: its whole front group goes to the best destination (GDD §2.3).</summary>
        public MoveResult TapTube(int tubeIndex)
        {
            if (State != BoardState.Playing) return new MoveResult(RejectReason.NotPlaying, State);
            if (tubeIndex < 0 || tubeIndex >= _tubes.Count) return new MoveResult(RejectReason.NotTappable, State);

            Tube source = _tubes[tubeIndex];
            int run = source.IsActive ? source.TopRunLength() : 0;
            if (run == 0) return new MoveResult(RejectReason.NotTappable, State);

            SquadColor color = source.Top.Color;
            var moves = new List<BuddyMove>();
            // Squad Sort GDD §1.2: container to container only while the Center Floor has a free tile to walk through
            Tube dest = PlazaFree > 0 ? FindTubeFor(color, source) : null;
            int blocked = PlazaFree > 0 ? BlockedTubeFor(color, source, dest) : -1;

            if (dest != null)
            {
                int n = Math.Min(run, dest.Free);
                for (int i = 0; i < n; i++) MoveTubeToTube(source, dest, moves);
                GatherFromPlaza(dest, color, moves);
                return Finish(moves, dest, blocked);
            }

            int free = PlazaFree;
            if (free == 0) return new MoveResult(RejectReason.NoSpace, State);
            int count = Math.Min(run, free);
            for (int i = 0; i < count; i++)
            {
                int slot = source.Count - 1;
                Buddy b = source.Pop();
                PlazaCell cell = NearestFreeCell(source.Mouth);
                cell.Occupant = b;
                moves.Add(new BuddyMove(b.Id, BuddyLocation.InTube(source.Index, slot), BuddyLocation.OnPlaza(cell.Index)));
            }

            return Finish(moves, null, blocked);
        }

        // ------------------------------------------------------------------ select, then drop

        /// <summary>A tube can be picked up from: it is open and its front buddy is revealed.</summary>
        public bool CanPickTube(int tubeIndex)
            => State == BoardState.Playing && tubeIndex >= 0 && tubeIndex < _tubes.Count && _tubes[tubeIndex].IsActive && _tubes[tubeIndex].TopRunLength() > 0;

        /// <summary>A plaza cell can be picked up from: someone stands on it.</summary>
        public bool CanPickPlaza(int cellIndex)
            => State == BoardState.Playing && cellIndex >= 0 && cellIndex < _plaza.Count && !_plaza[cellIndex].IsFree;

        /// <summary>
        /// The front group of tube <paramref name="from"/> walks into tube <paramref name="to"/> as far as
        /// it has room, then plaza buddies of the colour follow (GDD §2.2b-10). The destination must be
        /// open and empty, or show the same colour at its front.
        /// </summary>
        public MoveResult MoveTubeToTube(int from, int to)
        {
            if (State != BoardState.Playing) return new MoveResult(RejectReason.NotPlaying, State);
            if (!CanPickTube(from)) return new MoveResult(RejectReason.NotTappable, State);
            Tube source = _tubes[from];
            SquadColor color = source.Top.Color;
            if (to < 0 || to >= _tubes.Count || to == from || !Accepts(_tubes[to], color))
                return new MoveResult(RejectReason.WrongDestination, State, RefusedBy(to, color));
            if (PlazaFree == 0) return new MoveResult(RejectReason.NoSpace, State);   // GDD §1.2: no free tile to walk through

            Tube dest = _tubes[to];
            var moves = new List<BuddyMove>();
            int n = Math.Min(source.TopRunLength(), dest.Free);
            for (int i = 0; i < n; i++) MoveTubeToTube(source, dest, moves);
            GatherFromPlaza(dest, color, moves);
            return Finish(moves, dest);
        }

        /// <summary>
        /// The front group of tube <paramref name="from"/> steps out onto the plaza: the first onto
        /// <paramref name="cellIndex"/> if it is free, the rest onto the free cells nearest it.
        /// </summary>
        public MoveResult MoveTubeToPlaza(int from, int cellIndex)
        {
            if (State != BoardState.Playing) return new MoveResult(RejectReason.NotPlaying, State);
            if (!CanPickTube(from)) return new MoveResult(RejectReason.NotTappable, State);
            if (cellIndex < 0 || cellIndex >= _plaza.Count) return new MoveResult(RejectReason.WrongDestination, State);
            int free = PlazaFree;
            if (free == 0) return new MoveResult(RejectReason.NoSpace, State);

            Tube source = _tubes[from];
            GridPos target = _plaza[cellIndex].Pos;
            var moves = new List<BuddyMove>();
            int count = Math.Min(source.TopRunLength(), free);
            for (int i = 0; i < count; i++)
            {
                int slot = source.Count - 1;
                Buddy b = source.Pop();
                PlazaCell cell = NearestFreeCell(target);
                cell.Occupant = b;
                moves.Add(new BuddyMove(b.Id, BuddyLocation.InTube(source.Index, slot), BuddyLocation.OnPlaza(cell.Index)));
            }

            return Finish(moves, null);
        }

        /// <summary>
        /// The plaza buddy on <paramref name="cellIndex"/> walks into tube <paramref name="to"/>; plaza
        /// buddies of its colour follow while there is room.
        /// </summary>
        public MoveResult MovePlazaToTube(int cellIndex, int to)
        {
            if (State != BoardState.Playing) return new MoveResult(RejectReason.NotPlaying, State);
            if (!CanPickPlaza(cellIndex)) return new MoveResult(RejectReason.NotTappable, State);
            PlazaCell start = _plaza[cellIndex];
            SquadColor color = start.Occupant.Color;
            if (to < 0 || to >= _tubes.Count || !Accepts(_tubes[to], color))
                return new MoveResult(RejectReason.WrongDestination, State, RefusedBy(to, color));

            Tube dest = _tubes[to];
            Buddy first = start.Occupant;
            start.Occupant = null;
            dest.Push(first);
            var moves = new List<BuddyMove> { new BuddyMove(first.Id, BuddyLocation.OnPlaza(start.Index), BuddyLocation.InTube(dest.Index, dest.Count - 1)) };
            GatherFromPlaza(dest, color, moves);
            return Finish(moves, dest);
        }

        /// <summary>An open tube with room that is empty or shows <paramref name="color"/> at its front, and does not refuse the colour.</summary>
        public bool Accepts(Tube tube, SquadColor color)
            => tube != null && tube.IsActive && tube.Free > 0 && !tube.Refuses(color)
               && (tube.IsEmpty || (!tube.Top.Hidden && tube.Top.Color == color));

        // the index of tube `to` when only its restriction keeps `color` out, else -1
        private int RefusedBy(int to, SquadColor color)
        {
            if (to < 0 || to >= _tubes.Count) return -1;
            Tube t = _tubes[to];
            return t.Refuses(color) && t.IsActive && t.Free > 0 && (t.IsEmpty || (!t.Top.Hidden && t.Top.Color == color)) ? to : -1;
        }

        /// <summary>Tap a buddy on the plaza: every plaza buddy of its colour goes to the best tube (GDD §2.2b-4).</summary>
        public MoveResult TapPlaza(int cellIndex)
        {
            if (State != BoardState.Playing) return new MoveResult(RejectReason.NotPlaying, State);
            if (cellIndex < 0 || cellIndex >= _plaza.Count || _plaza[cellIndex].IsFree)
                return new MoveResult(RejectReason.NotTappable, State);

            SquadColor color = _plaza[cellIndex].Occupant.Color;
            Tube dest = FindTubeFor(color, null);
            int blocked = BlockedTubeFor(color, null, dest);
            if (dest == null) return new MoveResult(RejectReason.NoDestination, State, blocked);

            var moves = new List<BuddyMove>();
            GatherFromPlaza(dest, color, moves);
            return Finish(moves, dest, blocked);
        }

        /// <summary>Shuffle booster: reorder one active tube at random (GDD §3).</summary>
        public MoveResult Shuffle(int tubeIndex, IRandom random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (State != BoardState.Playing) return new MoveResult(RejectReason.NotPlaying, State);
            if (tubeIndex < 0 || tubeIndex >= _tubes.Count) return new MoveResult(RejectReason.NotTappable, State);
            Tube tube = _tubes[tubeIndex];
            if (!tube.IsActive || tube.Count < 2) return new MoveResult(RejectReason.NotTappable, State);

            List<Buddy> slots = tube.MutableSlots;
            var before = new Dictionary<int, int>(slots.Count);
            for (int i = 0; i < slots.Count; i++) before[slots[i].Id] = i;
            random.Shuffle(slots);

            var moves = new List<BuddyMove>();
            for (int i = 0; i < slots.Count; i++)
            {
                int old = before[slots[i].Id];
                if (old != i) moves.Add(new BuddyMove(slots[i].Id, BuddyLocation.InTube(tube.Index, old), BuddyLocation.InTube(tube.Index, i)));
            }

            return Finish(moves, tube);
        }

        /// <summary>
        /// Remove booster (Squad Sort GDD §1.5): the tapped buddy's colour fills one container with a whole squad, which clears.
        /// The target is the tapped buddy's container; for a floor buddy, the open container already showing the most buddies
        /// of that colour (none ⇒ refused). Every other-colour buddy in the target swaps places with a buddy of the colour from
        /// elsewhere (another open container or the floor), then more of the colour are pulled in until it holds a squad. Buddies
        /// in a closed house are never taken; a hidden buddy of the colour may be taken (it reveals and clears), one of another
        /// colour swapped out stays hidden. Refused, changing nothing, when fewer than a squad of the colour can be reached.
        /// Usable while playing and while out of space.
        /// </summary>
        /// <param name="buddyId">A front buddy of an open container (its revealed front group), or a buddy on the floor.</param>
        public MoveResult Remove(int buddyId)
        {
            if (State != BoardState.Playing && State != BoardState.OutOfSpace) return new MoveResult(RejectReason.NotPlaying, State);
            BuddyLocation? at = Locate(buddyId);
            if (!at.HasValue) return new MoveResult(RejectReason.NotTappable, State);

            Tube target;
            SquadColor color;
            if (at.Value.Kind == LocationKind.Tube)
            {
                Tube tube = _tubes[at.Value.Index];
                int run = tube.IsActive ? tube.TopRunLength() : 0;
                if (run == 0 || at.Value.Slot < tube.Count - run) return new MoveResult(RejectReason.NotTappable, State);
                target = tube;
                color = tube.Top.Color;
            }
            else
            {
                color = _plaza[at.Value.Index].Occupant.Color;
                target = null;
                int best = 0;
                foreach (Tube t in _tubes)
                {
                    if (!t.IsActive || t.Refuses(color)) continue;
                    int n = 0;
                    foreach (Buddy b in t.Slots) if (!b.Hidden && b.Color == color) n++;
                    if (n > best) { best = n; target = t; }
                }
                if (target == null) return new MoveResult(RejectReason.NoDestination, State);
            }

            // Who of the colour is outside the target and reachable: the floor first, then each open container from its
            // opening inward — the order in which they are taken.
            var pool = new List<BuddyLocation>();
            foreach (PlazaCell c in _plaza)
                if (!c.IsFree && c.Occupant.Color == color) pool.Add(BuddyLocation.OnPlaza(c.Index));
            foreach (Tube t in _tubes)
            {
                if (t == target || !t.IsActive) continue;
                for (int s = t.Count - 1; s >= 0; s--)
                    if (t.Slots[s].Color == color) pool.Add(BuddyLocation.InTube(t.Index, s));
            }

            List<Buddy> slots = target.MutableSlots;
            var others = new List<int>();   // target slots holding another colour
            for (int s = 0; s < slots.Count; s++) if (slots[s].Color != color) others.Add(s);
            int needed = SquadSize - (slots.Count - others.Count);
            if (needed <= 0 || pool.Count < needed || slots.Count - others.Count + needed > target.Capacity)
                return new MoveResult(RejectReason.NotTappable, State);

            var before = new Dictionary<int, BuddyLocation>();
            foreach (Tube t in _tubes)
                for (int s = 0; s < t.Count; s++) before[t.Slots[s].Id] = BuddyLocation.InTube(t.Index, s);
            foreach (PlazaCell c in _plaza)
                if (!c.IsFree) before[c.Occupant.Id] = BuddyLocation.OnPlaza(c.Index);

            // Swap: each other-colour buddy trades places with one of the colour.
            int next = 0;
            foreach (int s in others)
            {
                BuddyLocation from = pool[next++];
                Buddy outgoing = slots[s];
                Buddy incoming = TakeAt(from);
                PutAt(from, outgoing);
                slots[s] = incoming;
            }

            // Fill: the rest walk in. A container taken from closes the gap toward its closed end (no other way to keep a stack).
            var takenFromTubes = new List<(Tube tube, Buddy buddy)>();
            for (; next < needed; next++)
            {
                BuddyLocation from = pool[next];
                if (from.Kind == LocationKind.Plaza)
                {
                    PlazaCell cell = _plaza[from.Index];
                    slots.Add(cell.Occupant);
                    cell.Occupant = null;
                }
                else
                {
                    Tube t = _tubes[from.Index];
                    Buddy b = t.Slots[from.Slot];
                    takenFromTubes.Add((t, b));
                    slots.Add(b);
                }
            }
            foreach (var (t, b) in takenFromTubes) t.MutableSlots.Remove(b);
            foreach (Buddy b in slots) b.Hidden = false;   // a hidden buddy of the colour reveals as it joins the squad

            var moves = new List<BuddyMove>();
            foreach (KeyValuePair<int, BuddyLocation> kv in before)
            {
                BuddyLocation? now = Locate(kv.Key);
                if (now.HasValue && !now.Value.Equals(kv.Value)) moves.Add(new BuddyMove(kv.Key, kv.Value, now.Value));
            }

            if (State == BoardState.OutOfSpace) State = BoardState.Playing;
            return Finish(moves, target);
        }

        /// <summary>Whether <see cref="Remove"/> on this buddy would happen. A dry run: the board is left exactly as it was.</summary>
        public bool CanRemove(int buddyId)
        {
            BoardSnapshot before = Snapshot();
            bool ok = Remove(buddyId).Accepted;
            Restore(before);
            return ok;
        }

        /// <summary>
        /// The buddy Remove should take when no one taps (Squad Sort GDD §1.3 revive, and the lose flow): the colour with the
        /// most buddies on the floor (tie: the most buried in containers), through one of its floor buddies; with none on the
        /// floor that works, the first front buddy of a container that does. -1 when Remove can do nothing here.
        /// </summary>
        public int AutoRemoveBuddy()
        {
            List<int> order = AutoRemoveOrder();
            foreach (int id in order) if (CanRemove(id)) return id;
            return -1;
        }

        /// <summary>
        /// Like <see cref="AutoRemoveBuddy"/>, but only a Remove after which the board is no longer out of space — the revive must
        /// free the board. A swap leaves the floor as full as it was (each buddy swapped out stands where one of the colour
        /// left), so the first colour in GDD order may not do it. -1 when no Remove frees the board.
        /// </summary>
        public int FreeingRemoveBuddy()
        {
            foreach (int id in AutoRemoveOrder())
            {
                BoardSnapshot before = Snapshot();
                MoveResult r = Remove(id);
                bool frees = r.Accepted && State != BoardState.OutOfSpace;
                Restore(before);
                if (frees) return id;
            }
            return -1;
        }

        // the buddies AutoRemoveBuddy tries, in order: one floor buddy per colour (most on the floor first, tie: the most buried),
        // then every container's front buddy
        private List<int> AutoRemoveOrder()
        {
            var onFloor = new Dictionary<SquadColor, List<Buddy>>();
            foreach (PlazaCell c in _plaza)
            {
                if (c.IsFree) continue;
                if (!onFloor.TryGetValue(c.Occupant.Color, out var list)) onFloor[c.Occupant.Color] = list = new List<Buddy>();
                list.Add(c.Occupant);
            }

            int Buried(SquadColor color)
            {
                int n = 0;
                foreach (Tube t in _tubes)
                {
                    if (!t.IsActive) continue;
                    int front = t.Count - t.TopRunLength();
                    for (int s = 0; s < front; s++) if (t.Slots[s].Color == color) n++;
                }
                return n;
            }

            var colours = new List<SquadColor>(onFloor.Keys);
            colours.Sort((a, b) =>
            {
                int byFloor = onFloor[b].Count.CompareTo(onFloor[a].Count);
                return byFloor != 0 ? byFloor : Buried(b).CompareTo(Buried(a));
            });
            var order = new List<int>();
            foreach (SquadColor color in colours) order.Add(onFloor[color][0].Id);
            foreach (Tube t in _tubes)
                if (t.IsActive && t.TopRunLength() > 0) order.Add(t.Top.Id);
            return order;
        }

        private Buddy TakeAt(BuddyLocation at)
        {
            if (at.Kind == LocationKind.Plaza)
            {
                PlazaCell cell = _plaza[at.Index];
                Buddy b = cell.Occupant;
                cell.Occupant = null;
                return b;
            }

            return _tubes[at.Index].Slots[at.Slot];
        }

        private void PutAt(BuddyLocation at, Buddy buddy)
        {
            if (at.Kind == LocationKind.Plaza) _plaza[at.Index].Occupant = buddy;
            else _tubes[at.Index].MutableSlots[at.Slot] = buddy;
        }

        /// <summary>Add Container booster: one empty tube at the level's spare position. Returns its index, or -1.</summary>
        public int AddSpareTube(int capacity = SquadSize)
        {
            if (!CanAddSpareTube || State == BoardState.Won) return -1;
            var tube = new Tube(_tubes.Count, _spareMouth.Value, _spareDirection, capacity, houseColor: null, isSpare: true);
            _tubes.Add(tube);
            if (State == BoardState.OutOfSpace) State = BoardState.Playing;   // an empty tube is somewhere to go again
            return tube.Index;
        }

        /// <summary>Add Space (the Out of Space continue): a new plaza cell. Resumes play.</summary>
        public int AddPlazaCell(GridPos pos)
        {
            if (_plaza.Exists(c => c.Pos.Equals(pos))) throw new ArgumentException($"Plaza already has a cell at {pos}.");
            var cell = new PlazaCell(_plaza.Count, pos);
            _plaza.Add(cell);
            if (State == BoardState.OutOfSpace) State = BoardState.Playing;
            return cell.Index;
        }

        /// <summary>
        /// Where Add Space (the Out of Space continue) puts its cell: a free grid cell next to the plaza that no tube — nor the
        /// level's spare tube — uses; the lowest row first, then the one nearest the plaza's middle. Null when none is left.
        /// </summary>
        public GridPos? NextPlazaCell()
        {
            var used = new HashSet<GridPos>();
            foreach (PlazaCell c in _plaza) used.Add(c.Pos);
            foreach (Tube t in _tubes)
                for (int s = 0; s < t.Capacity; s++) used.Add(t.CellOf(s));
            if (_spareMouth.HasValue && CanAddSpareTube)
                for (int s = 0; s < SquadSize; s++) used.Add(_spareMouth.Value.Step(_spareDirection, s));

            double midX = 0;
            foreach (PlazaCell c in _plaza) midX += c.Pos.X;
            midX = _plaza.Count > 0 ? midX / _plaza.Count : 0;

            GridPos? best = null;
            foreach (PlazaCell c in _plaza)
            foreach (TubeDirection d in new[] { TubeDirection.Down, TubeDirection.Left, TubeDirection.Right, TubeDirection.Up })
            {
                GridPos n = c.Pos.Step(d, 1);
                if (used.Contains(n)) continue;
                if (best == null || n.Y > best.Value.Y
                    || (n.Y == best.Value.Y && Math.Abs(n.X - midX) < Math.Abs(best.Value.X - midX)))
                    best = n;
            }

            return best;
        }

        // ------------------------------------------------------------------ undo

        /// <summary>
        /// Show a buddy's colour for good (Squad Sort GDD §1.5: a hidden buddy that a move revealed stays revealed when Undo
        /// rewinds that move). False when the buddy is not on the board or was not hidden.
        /// </summary>
        public bool Reveal(int buddyId)
        {
            foreach (Tube t in _tubes)
                foreach (Buddy b in t.Slots)
                    if (b.Id == buddyId)
                    {
                        if (!b.Hidden) return false;
                        b.Hidden = false;
                        return true;
                    }
            return false;
        }

        public BoardSnapshot Snapshot() => new BoardSnapshot(_tubes.ConvertAll(t => t.CloneWithBuddies()), _plaza.ConvertAll(c => c.CloneWithBuddy()), State);

        public void Restore(BoardSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            _tubes = snapshot.Tubes.ConvertAll(t => t.CloneWithBuddies());
            _plaza = snapshot.Plaza.ConvertAll(c => c.CloneWithBuddy());
            State = snapshot.State;
        }

        // ------------------------------------------------------------------ queries

        /// <summary>Where a buddy stands now, or null if its squad has left the board.</summary>
        public BuddyLocation? Locate(int buddyId)
        {
            foreach (Tube t in _tubes)
                for (int i = 0; i < t.Count; i++)
                    if (t.Slots[i].Id == buddyId) return BuddyLocation.InTube(t.Index, i);
            foreach (PlazaCell c in _plaza)
                if (c.Occupant != null && c.Occupant.Id == buddyId) return BuddyLocation.OnPlaza(c.Index);
            return null;
        }

        public int BuddiesRemaining()
        {
            int n = 0;
            foreach (Tube t in _tubes) n += t.Count;
            foreach (PlazaCell c in _plaza) if (!c.IsFree) n++;
            return n;
        }

        /// <summary>
        /// The tube a group of <paramref name="color"/> would go to: an active tube whose front matches and
        /// has room (longest matching run first), else an empty active tube; never <paramref name="exclude"/>.
        /// </summary>
        public Tube FindTubeFor(SquadColor color, Tube exclude)
        {
            Tube best = null;
            int bestRun = -1;
            foreach (Tube t in _tubes)
            {
                if (t == exclude || !t.IsActive || t.Free == 0 || t.IsEmpty || t.Refuses(color)) continue;
                if (t.Top.Hidden || t.Top.Color != color) continue;
                int run = t.TopRunLength();
                if (run > bestRun)
                {
                    best = t;
                    bestRun = run;
                }
            }

            if (best != null) return best;
            foreach (Tube t in _tubes)
                if (t != exclude && t.IsActive && t.IsEmpty && !t.Refuses(color))
                    return t;
            return null;
        }

        /// <summary>
        /// The Restricted Container a group of <paramref name="color"/> would have walked into but for its sign — one that would
        /// beat <paramref name="chosen"/> by <see cref="FindTubeFor"/>'s own order (a matching front first, then empty) — or -1.
        /// The View flashes that sign so the player sees why the group went elsewhere.
        /// </summary>
        private int BlockedTubeFor(SquadColor color, Tube exclude, Tube chosen)
        {
            bool chosenMatches = chosen != null && !chosen.IsEmpty;
            int chosenRun = chosenMatches ? chosen.TopRunLength() : -1;
            foreach (Tube t in _tubes)
            {
                if (t == exclude || !t.Refuses(color) || !t.IsActive || t.Free == 0) continue;
                if (!t.IsEmpty && !t.Top.Hidden && t.Top.Color == color && t.TopRunLength() > chosenRun) return t.Index;
                if (t.IsEmpty && !chosenMatches && chosen == null) return t.Index;
            }
            return -1;
        }

        // ------------------------------------------------------------------ internals

        private void MoveTubeToTube(Tube from, Tube to, List<BuddyMove> moves)
        {
            int fromSlot = from.Count - 1;
            Buddy b = from.Pop();
            to.Push(b);
            moves.Add(new BuddyMove(b.Id, BuddyLocation.InTube(from.Index, fromSlot), BuddyLocation.InTube(to.Index, to.Count - 1)));
        }

        /// <summary>Plaza buddies of the colour follow into the tube, nearest the mouth first (GDD §2.2b-10).</summary>
        private void GatherFromPlaza(Tube dest, SquadColor color, List<BuddyMove> moves)
        {
            while (dest.Free > 0)
            {
                PlazaCell nearest = null;
                int best = int.MaxValue;
                foreach (PlazaCell c in _plaza)
                {
                    if (c.IsFree || c.Occupant.Color != color) continue;
                    int d = c.Pos.ManhattanTo(dest.Mouth);
                    if (d < best)
                    {
                        best = d;
                        nearest = c;
                    }
                }

                if (nearest == null) return;
                Buddy b = nearest.Occupant;
                nearest.Occupant = null;
                dest.Push(b);
                moves.Add(new BuddyMove(b.Id, BuddyLocation.OnPlaza(nearest.Index), BuddyLocation.InTube(dest.Index, dest.Count - 1)));
            }
        }

        private PlazaCell NearestFreeCell(GridPos from)
        {
            PlazaCell nearest = null;
            int best = int.MaxValue;
            foreach (PlazaCell c in _plaza)
            {
                if (!c.IsFree) continue;
                int d = c.Pos.ManhattanTo(from);
                if (d < best)
                {
                    best = d;
                    nearest = c;
                }
            }

            return nearest;
        }

        private MoveResult Finish(List<BuddyMove> moves, Tube touched, int blocked = -1)
        {
            var cleared = new List<int>();
            var opened = new List<int>();
            var revealed = new List<int>();
            var iced = new List<int>();

            // A completion can open a house whose contents complete at once — loop until stable.
            var check = new Queue<Tube>();
            if (touched != null) check.Enqueue(touched);
            while (check.Count > 0)
            {
                Tube t = check.Dequeue();
                if (!IsCompleteSquad(t)) continue;

                SquadColor color = t.Top.Color;
                t.ClearSlots();
                t.Cleared = true;
                cleared.Add(t.Index);

                foreach (Tube house in _tubes)
                {
                    if (!house.Locked || house.HouseColor != color) continue;
                    house.Locked = false;
                    opened.Add(house.Index);
                    check.Enqueue(house);
                }

                // Locked Container (Squad Sort GDD §1.4): every squad that clears anywhere cracks the ice by one; at 0 it breaks.
                foreach (Tube ice in _tubes)
                {
                    if (!ice.Frozen) continue;
                    ice.Ice--;
                    if (!iced.Contains(ice.Index)) iced.Add(ice.Index);
                    if (!ice.Frozen) check.Enqueue(ice);
                }
            }

            RevealTops(revealed);

            if (BuddiesRemaining() == 0) State = BoardState.Won;
            else if (_outOfSpaceOnFullPlaza && !HasTubeMove()) State = BoardState.OutOfSpace;

            return new MoveResult(moves, cleared, opened, revealed, State, iced, blocked);
        }

        /// <summary>
        /// The board is stuck when no move is left (Squad Sort GDD §1.1, §1.4 fail-safe). While the floor has a free tile, any
        /// open container with a front group can always send it out. With the floor full, containers cannot pass groups to
        /// each other (§1.2 — there is no free tile to walk through), so the only move left is a floor buddy walking into a
        /// container that accepts its colour. A free floor can still be stuck: every container left is closed, frozen or
        /// empty and none takes what stands on the floor.
        /// </summary>
        private bool HasTubeMove()
        {
            if (PlazaFree > 0)
                foreach (Tube t in _tubes)
                    if (t.IsActive && t.TopRunLength() > 0)
                        return true;
            foreach (PlazaCell c in _plaza)
                if (!c.IsFree && FindTubeFor(c.Occupant.Color, null) != null)
                    return true;
            return false;
        }

        private static bool IsCompleteSquad(Tube t)
        {
            if (!t.IsActive || t.Count != t.Capacity || t.Count < SquadSize) return false;
            SquadColor color = t.Slots[0].Color;
            foreach (Buddy b in t.Slots)
                if (b.Hidden || b.Color != color) return false;
            return true;
        }

        /// <summary>The front buddy of every open tube is visible (GDD §2.2b-11).</summary>
        private void RevealTops(List<int> revealed)
        {
            foreach (Tube t in _tubes)
            {
                if (!t.IsActive || t.IsEmpty || !t.Top.Hidden) continue;
                t.Top.Hidden = false;
                revealed?.Add(t.Top.Id);
            }
        }
    }

    /// <summary>A deep copy of the board for Undo.</summary>
    public sealed class BoardSnapshot
    {
        internal BoardSnapshot(List<Tube> tubes, List<PlazaCell> plaza, BoardState state)
        {
            Tubes = tubes;
            Plaza = plaza;
            State = state;
        }

        internal List<Tube> Tubes { get; }
        internal List<PlazaCell> Plaza { get; }
        internal BoardState State { get; }
    }
}
