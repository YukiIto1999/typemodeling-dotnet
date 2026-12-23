using System.Net;
using System.Net.Sockets;

namespace TypeModeling.Specification;

/// <summary>名前解決の後の address の公開の範囲かの判定</summary>
/// <remarks>
/// 拒む範囲: ループバックとプライベートとリンクローカル(クラウドのメタデータの宛先を含む)と予約済みの範囲
/// IPv4 を写した IPv6 の address の元の IPv4 での判定
/// IPv6 の許す範囲は 2000::/3 の全体の unicast から文書用と変換用と 6to4 を除いたもの
/// </remarks>
public static class PublicAddress
{
    // IPv4 の拒む範囲の先頭と prefix の長さ(IANA IPv4 Special-Purpose Address Registry と multicast と将来の予約)
    private static readonly (uint Network, int Length)[] RefusedV4 =
    [
        (V4(0, 0, 0, 0), 8),
        (V4(10, 0, 0, 0), 8),
        (V4(100, 64, 0, 0), 10),
        (V4(127, 0, 0, 0), 8),
        (V4(169, 254, 0, 0), 16),
        (V4(172, 16, 0, 0), 12),
        (V4(192, 0, 0, 0), 24),
        (V4(192, 0, 2, 0), 24),
        (V4(192, 88, 99, 0), 24),
        (V4(192, 168, 0, 0), 16),
        (V4(198, 18, 0, 0), 15),
        (V4(198, 51, 100, 0), 24),
        (V4(203, 0, 113, 0), 24),
        (V4(224, 0, 0, 0), 4),
        (V4(240, 0, 0, 0), 4),
    ];

    /// <summary>公開の address か</summary>
    /// <param name="address">名前解決の後の address</param>
    /// <returns>接続を許す公開の address のときの真</returns>
    public static bool Is(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily switch
        {
            AddressFamily.InterNetwork => IsPublicV4(address),
            AddressFamily.InterNetworkV6 => IsPublicV6(address),
            _ => false,
        };
    }

    private static bool IsPublicV4(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        var value = V4(bytes[0], bytes[1], bytes[2], bytes[3]);
        return !RefusedV4.Any(range =>
            value >> (32 - range.Length) == range.Network >> (32 - range.Length)
        );
    }

    /// <summary>2000::/3 の中の 2001::/23(IETF の割り当てと Teredo)と 2001:db8::/32(文書用)と 2002::/16(6to4)の外</summary>
    private static bool IsPublicV6(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        var first = (bytes[0] << 8) | bytes[1];
        return (bytes[0] & 0xE0) == 0x20
            && !(first == 0x2001 && bytes[2] < 0x02)
            && !(first == 0x2001 && bytes[2] == 0x0D && bytes[3] == 0xB8)
            && first != 0x2002;
    }

    private static uint V4(int a, int b, int c, int d) =>
        ((uint)a << 24) | ((uint)b << 16) | ((uint)c << 8) | (uint)d;
}
