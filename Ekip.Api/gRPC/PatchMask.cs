using Ekip.Application.Contracts;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;

namespace Ekip.Api.gRPC;

internal sealed class PatchMask
{
    private readonly HashSet<string> paths = new(StringComparer.Ordinal);

    public PatchMask(FieldMask? mask, params string[] allowed)
    {
        if (mask is null || mask.Paths.Count == 0) throw Invalid("Missing update_mask.");
        foreach (var path in mask.Paths)
            if (!allowed.Contains(path) || !paths.Add(path)) throw Invalid("Invalid update_mask path.");
    }

    public static RpcException Invalid(string reason) => new(new Status(StatusCode.InvalidArgument, reason));

    public PatchField<T> Read<T>(string path, bool present, T value, bool nullable = false)
    {
        if (!paths.Contains(path)) return default;
        if (!present && !nullable) throw Invalid($"Missing value for {path}.");
        return PatchField<T>.Set(present ? value : default!);
    }
}
