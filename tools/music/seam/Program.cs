using System.Text;
using NVorbis;

// Where the loop of each .ogg may start, for the reader of the game: it goes back to LOOPSTART, and from there on one piece
// (1024 samples) later each time, comparing what it gets with the file read from its beginning to its end.
//
//     dotnet run -p:Game=<folder of tModLoader> -- ../../../Pokerraria/Sounds/Music/Leader*.ogg
//
// o lands on the exact sample, . lands somewhere else, X never comes back (the game would freeze). compose.py takes the
// number of a piece in the middle of a long row of o as the seam of each song.
const int piece = 1024;
foreach (var file in args)
{
    int start, end, many;
    float[] whole;
    using (var reader = new VorbisReader(file))
    {
        start = int.Parse(reader.Tags.GetTagSingle("LOOPSTART"));
        end = int.Parse(reader.Tags.GetTagSingle("LOOPEND"));
        many = (int)Math.Min(90, (reader.TotalSamples - end) / piece);
        whole = new float[(start + (many + 2) * piece) * 2];
        for (var got = 0; got < whole.Length;)
        {
            var read = reader.ReadSamples(whole, got, Math.Min(piece * 2, whole.Length - got));
            if (read == 0)
                break;
            got += read;
        }
    }

    var lands = new StringBuilder();
    for (var i = 0; i < many; i++)
    {
        var at = start + i * piece;
        var how = 'X';
        var try_ = new Thread(() =>
        {
            var reader = new VorbisReader(file);
            var buffer = new float[piece * 2];
            reader.ReadSamples(buffer, 0, buffer.Length);
            reader.DecodedPosition = at;
            reader.ReadSamples(buffer, 0, buffer.Length);
            var off = 0.0;
            for (var k = 0; k < 1600; k++)
                off += Math.Abs(buffer[k] - whole[at * 2 + k]);
            how = off / 1600 < 1e-4 ? 'o' : '.';
        }) { IsBackground = true };
        try_.Start();
        try_.Join(4000);
        lands.Append(how);
    }

    Console.WriteLine($"{Path.GetFileNameWithoutExtension(file),-16}{start}..{end}  {lands}");
}

Environment.Exit(0);
