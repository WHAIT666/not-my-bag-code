using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NotMyBag.Client;

namespace NotMyBag.Bootstrap
{
    /// <summary>Finds checks and components by their attributes, so that a new one needs no change here.</summary>
    public static class Found
    {
        private static readonly List<Type> Ours = AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name.StartsWith("NotMyBag."))
            .SelectMany(a => a.GetTypes()).OrderBy(t => t.FullName, StringComparer.Ordinal).ToList();

        public static IEnumerable<Type> Components => Ours.Where(t => t.GetCustomAttribute<StartsWithGameAttribute>() != null);

        public static IEnumerable<(Type Type, CheckAttribute Check)> Checks => Ours.SelectMany(t => t.GetCustomAttributes<CheckAttribute>().Select(c => (t, c)));
    }
}
