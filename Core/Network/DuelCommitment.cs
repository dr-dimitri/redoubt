using System.Security.Cryptography;

namespace Redoubt;

// All fields preceding a variable-length frame have fixed lengths. The frame
// starts with the tick (its complement for the final result). Never disclose
// the fresh salt, even for an idle step, before receiving the peer's digest.
internal static class DuelCommitment
{
    internal const int Size=SHA256.HashSizeInBytes;
    internal const int SaltSize=16;

    private static byte[] Hash(ReadOnlySpan<byte> data) => SHA256.HashData(data);

    internal static byte[] Offer(DuelSettings settings,ReadOnlySpan<byte> challenge) =>
        Hash([.."Redoubt/offer"u8,..settings.Encode(),..challenge]);

    internal static byte[] Seed(byte[] offer,Side side,byte[] random) =>
        Hash([.."Redoubt/seed"u8,..offer,(byte)side,..random]);

    internal static byte[] Start(byte[] offer,Side side,byte[] local,byte[] remote,byte[] commitment)
    {
        if (!CryptographicOperations.FixedTimeEquals(commitment,Seed(offer,side.Other(),remote)))
            throw new InvalidDataException();
        var (blue,gold)=side==Side.Blue ? (local,remote) : (remote,local);
        return Hash([.."Redoubt/game"u8,..offer,..blue,..gold]);
    }

    internal static byte[] Step(byte[] game,Side side,ReadOnlySpan<byte> salt,ReadOnlySpan<byte> payload) =>
        Hash([.."Redoubt/step"u8,..game,(byte)side,..salt,..payload]);

    internal static void Verify(byte[] game,Side side,ReadOnlySpan<byte> salt,byte[] payload,byte[] commitment)
    {
        if (!CryptographicOperations.FixedTimeEquals(commitment,Step(game,side,salt,payload)))
            throw new InvalidDataException();
    }
}
