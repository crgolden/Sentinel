namespace Sentinel.Components.Shared;

using Sentinel.Sessions;

public sealed record PermissionDecided(SessionPermission Permission, PermissionDecision Decision);
