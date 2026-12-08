using System.Security;
using System.Security.Permissions;

// Lets the game load code that touches publicized (normally private) members.
#pragma warning disable CS0618
[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]
#pragma warning restore CS0618
[module: UnverifiableCode]
