//-----------------------------------------------------------------------
// <copyright file="EnumeratorEnumerable.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

using System;
using System.Collections;
using System.Collections.Generic;

namespace Akka.Streams.Util
{
    /// <summary>
    /// Enumerable that creates an enumerator from a supplied factory.
    /// </summary>
    /// <typeparam name="T">Type of elements produced by the enumerator.</typeparam>
    public class EnumeratorEnumerable<T> : IEnumerable<T>
    {
        private readonly Func<IEnumerator<T>> _enumeratorFactory;

        /// <summary>
        /// Initializes a new instance of the <see cref="EnumeratorEnumerable{T}"/> class.
        /// </summary>
        /// <param name="enumeratorFactory">The method used to create an <see cref="IEnumerator{T}"/> to iterate over this enumerable.</param>
        public EnumeratorEnumerable(Func<IEnumerator<T>> enumeratorFactory)
        {
            _enumeratorFactory = enumeratorFactory;
        }

        
        public IEnumerator<T> GetEnumerator() => _enumeratorFactory();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>
    /// Enumerable backed by one enumerator that restarts with a factory-created sequence when the current sequence ends.
    /// </summary>
    /// <typeparam name="T">Type of elements produced by each enumerator.</typeparam>
    public class ContinuallyEnumerable<T> : IEnumerable<T>
    {
        /// <summary>
        /// Enumerator that starts a new factory-created sequence when the current sequence ends.
        /// </summary>
        public sealed class ContinuallyEnumerator : IEnumerator<T>
        {
#nullable enable
            private readonly Func<IEnumerator<T>> _enumeratorFactory;
            private IEnumerator<T>? _current;
#nullable restore

            /// <summary>
            /// Initializes a new instance of the <see cref="ContinuallyEnumerable{T}.ContinuallyEnumerator" /> class.
            /// </summary>
            /// <param name="enumeratorFactory">The method used to create an <see cref="IEnumerator{T}"/> to iterate over an enumerable.</param>
            public ContinuallyEnumerator(Func<IEnumerator<T>> enumeratorFactory)
            {
                _enumeratorFactory = enumeratorFactory;
            }

            /// <summary>Releases the active enumerator while retaining the factory for future cycles.</summary>
            public void Dispose()
            {
                var current = _current;
                _current = null;
                current?.Dispose();
            }

            /// <exception cref="ArgumentException">The factory returned an empty enumerator.</exception>
            public bool MoveNext()
            {
                if (_current != null && _current.MoveNext())
                    return true;

                Dispose();
                _current = _enumeratorFactory();
                if (!_current.MoveNext())
                    throw new ArgumentException("empty iterator");

                return true;
            }

            /// <inheritdoc />
            public void Reset()
            {
                Dispose();
                _current = _enumeratorFactory();
            }

            public T Current => _current.Current;

            object IEnumerator.Current => Current;
        }

        private readonly ContinuallyEnumerator _continuallyEnumerator;

        /// <summary>
        /// Initializes a new instance of the <see cref="ContinuallyEnumerable{T}" /> class.
        /// </summary>
        /// <param name="enumeratorFactory">The method used to create an <see cref="IEnumerator{T}"/> to iterate over this enumerable.</param>
        public ContinuallyEnumerable(Func<IEnumerator<T>> enumeratorFactory)
        {
            _continuallyEnumerator = new ContinuallyEnumerator(enumeratorFactory);
        }

       
        public IEnumerator<T> GetEnumerator() => _continuallyEnumerator;

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
