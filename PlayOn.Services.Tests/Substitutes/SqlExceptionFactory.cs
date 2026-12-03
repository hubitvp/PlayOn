using Microsoft.Data.SqlClient;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace PlayOn.Services.Tests.Substitutes;

/// <summary>
/// Creates a <see cref="SqlException"/> with a given error number. <c>SqlException</c> has no public
/// constructor, so this uses reflection and is written to cope with different versions of
/// Microsoft.Data.SqlClient. When no way of creating one works, <see cref="TryCreate"/> returns
/// <c>null</c> and the calling tests report "inconclusive" instead of failing.
/// </summary>
internal static class SqlExceptionFactory
{
    private const BindingFlags AnyMember =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public static SqlException? TryCreate(int number)
    {
        try
        {
            var error = CreateError(number);
            var errors = CreateErrorCollection(error);

            var exception = CreateWithFactoryMethod(errors) ?? CreateWithoutConstructor(errors);

            // Never hand out an exception that does not carry the requested number.
            return exception?.Number == number ? exception : null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static SqlError CreateError(int number)
    {
        var constructor = typeof(SqlError)
            .GetConstructors(AnyMember)
            .Where(c => c.GetParameters().Length > 0 && c.GetParameters()[0].ParameterType == typeof(int))
            .OrderBy(c => c.GetParameters().Length)
            .First();

        var arguments = constructor
            .GetParameters()
            .Select((p, index) => index == 0 ? number : DefaultFor(p.ParameterType))
            .ToArray();

        return (SqlError)constructor.Invoke(arguments);
    }

    private static SqlErrorCollection CreateErrorCollection(SqlError error)
    {
        var collection = (SqlErrorCollection)Activator.CreateInstance(typeof(SqlErrorCollection), nonPublic: true)!;

        typeof(SqlErrorCollection)
            .GetMethod("Add", AnyMember, [typeof(SqlError)])!
            .Invoke(collection, [error]);

        return collection;
    }

    private static SqlException? CreateWithFactoryMethod(SqlErrorCollection errors)
    {
        var factories = typeof(SqlException)
            .GetMethods(AnyMember)
            .Where(m => m.IsStatic && m.Name == "CreateException" && m.ReturnType == typeof(SqlException))
            .Where(m => m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(SqlErrorCollection))
            .OrderBy(m => m.GetParameters().Length);

        foreach (var factory in factories)
        {
            try
            {
                var arguments = factory
                    .GetParameters()
                    .Select((p, index) => index == 0 ? errors : DefaultFor(p.ParameterType))
                    .ToArray();

                if (factory.Invoke(null, arguments) is SqlException created && created.Errors.Count > 0)
                {
                    return created;
                }
            }
            catch (Exception exception) when (exception is TargetInvocationException or ArgumentException)
            {
                // Try the next overload.
            }
        }

        return null;
    }

    private static SqlException? CreateWithoutConstructor(SqlErrorCollection errors)
    {
        var field = typeof(SqlException)
            .GetFields(AnyMember)
            .FirstOrDefault(f => f.FieldType == typeof(SqlErrorCollection));

        if (field == null)
        {
            return null;
        }

        var exception = (SqlException)RuntimeHelpers.GetUninitializedObject(typeof(SqlException));
        field.SetValue(exception, errors);

        return exception.Errors.Count > 0 ? exception : null;
    }

    private static object? DefaultFor(Type type)
    {
        if (type == typeof(string))
        {
            return "test";
        }

        return type.IsValueType ? Activator.CreateInstance(type) : null;
    }
}
