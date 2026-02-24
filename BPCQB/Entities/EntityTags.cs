using System;

namespace Entities
{
    /// <summary>
    /// Marker attribute for types that represent Sonar -> DB entities (raw data coming from Sonar or used during sync flow).
    /// This is only a documentation aid to group models; it has no runtime behavior.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class SonarToDbEntAttribute : Attribute { }

    /// <summary>
    /// Marker attribute for types that represent DB -> Frontend entities (DTOs or aggregates returned to the UI).
    /// Use this to clearly separate mapping responsibilities in the codebase.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class DbToFrontendEntAttribute : Attribute { }
}
