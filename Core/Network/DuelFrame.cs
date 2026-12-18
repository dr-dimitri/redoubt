using System.Buffers.Binary;

namespace Redoubt;

// Size (u16 LE) followed by the expected tick (i32 LE), periodic checksum
// and zero or more commands. An idle step has no command count or padding.
internal static class DuelFrame
{
    internal const int MaxBytes=1536, MaxCommands=8, MaxUnits=192;
    internal const int Interval=4*Battle.TicksPerSecond;

    internal static byte[] Encode(int tick,ulong checksum,IReadOnlyList<PlayerCommand> commands)
    {
        using var buffer=new MemoryStream();
        using var writer=new BinaryWriter(buffer);
        writer.Write((ushort)0);
        writer.Write(tick);
        if (tick%Interval==0) writer.Write(checksum);
        foreach (var command in commands)
        {
            int flags=(command.Point!=null ? 64 : 0) | (command.End!=null ? 128 : 0);
            writer.Write((byte)((int)command.Action | flags));
            writer.Write((byte)command.Value);
            writer.Write((byte)command.Option);
            writer.Write((byte)command.Ids.Length);
            foreach (int id in command.Ids) writer.Write7BitEncodedInt(id);
            if (command.Point is Cell point) { writer.Write((byte)point.X); writer.Write((byte)point.Y); }
            if (command.End is Cell end) { writer.Write((byte)end.X); writer.Write((byte)end.Y); }
            if (command.Plan is { } plan)
            {
                writer.Write((byte)(plan.Roster.Length | (plan.TakeFree ? 128 : 0)));
                foreach (var kind in plan.Roster) writer.Write((byte)kind);
            }
        }
        byte[] frame=buffer.ToArray();
        if (frame.Length>MaxBytes+2) throw new InvalidDataException();
        BinaryPrimitives.WriteUInt16LittleEndian(frame,(ushort)(frame.Length-2));
        return frame;
    }

    internal static PlayerCommand[] Decode(byte[] payload,int tick,ulong checksum,Scenario map)
    {
        if (payload.Length>MaxBytes) throw new InvalidDataException();
        using var buffer=new MemoryStream(payload,false);
        using var reader=new BinaryReader(buffer);
        try
        {
            if (reader.ReadInt32()!=tick) throw new InvalidDataException();
            if (tick%Interval==0 && reader.ReadUInt64()!=checksum)
                throw new InvalidDataException("Spielstände weichen ab");
            List<PlayerCommand> commands=[];
            int units=0;
            while (buffer.Position<buffer.Length)
            {
                if (commands.Count>=MaxCommands) throw new InvalidDataException();
                int tag=reader.ReadByte();
                var action=(PlayerAction)(tag & 63);
                int value=reader.ReadByte(), option=reader.ReadByte(), count=reader.ReadByte();
                units+=count;
                if (units>MaxUnits) throw new InvalidDataException();
                var ids=new int[count];
                for (int i=0;i<count;i++) ids[i]=reader.Read7BitEncodedInt();
                Cell? point=(tag & 64)!=0 ? new(reader.ReadByte(),reader.ReadByte()) : null;
                Cell? end=(tag & 128)!=0 ? new(reader.ReadByte(),reader.ReadByte()) : null;
                PlatoonPlan? plan=null;
                if (action is PlayerAction.Plan or PlayerAction.Fill)
                {
                    int spec=reader.ReadByte();
                    int length=spec & 127;
                    if (length>Platoon.Limit) throw new InvalidDataException();
                    var roster=new Kind[length];
                    for (int i=0;i<length;i++) roster[i]=(Kind)reader.ReadByte();
                    plan=new([..roster],(spec & 128)!=0);
                }
                var command=new PlayerCommand(action,value,option,ids,point,end,plan);
                if (!command.Valid(map)) throw new InvalidDataException();
                commands.Add(command);
            }
            return [..commands];
        }
        catch (Exception ex) when (ex is EndOfStreamException or FormatException)
        {
            throw new InvalidDataException("Fehlerhafter Spielbefehl",ex);
        }
    }
}
