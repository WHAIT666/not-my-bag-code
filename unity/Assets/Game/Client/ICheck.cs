using System;
using System.Collections;

namespace NotMyBag.Client
{
    /// <summary>A check inside the built game. Boot finds it by its attribute. Also add [Preserve], or the build may leave it out.</summary>
    public interface ICheck
    {
        /// <summary>Null when it passed.</summary>
        string Problem { get; }
        string Report { get; }
        /// <param name="argument">The one that chose this check, without the dash.</param>
        IEnumerator Run(string argument);
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class CheckAttribute : Attribute
    {
        public CheckAttribute(string argument, string name) { Argument = argument; Name = name; }
        public string Argument { get; }
        public string Name { get; }
    }

    /// <summary>A component that the game always has. Boot adds it. Also add [Preserve].</summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class StartsWithGameAttribute : Attribute { }
}
