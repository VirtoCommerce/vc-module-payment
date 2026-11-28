using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using VirtoCommerce.Platform.Core.Settings;

namespace VirtoCommerce.PaymentModule.Core
{
    [ExcludeFromCodeCoverage]
    public class ModuleConstants
    {
        public static class Security
        {
            public static class Permissions
            {
                public const string Read = "payment:read";
                public const string Update = "payment:update";

                public static string[] AllPermissions { get; } = [Read, Update];
            }
        }

        public static class Settings
        {
            public static class General
            {
                public static IEnumerable<SettingDescriptor> AllSettings => Enumerable.Empty<SettingDescriptor>();
            }

            public static class DefaultManualPaymentMethod
            {
                public static readonly SettingDescriptor ExampleSetting = new SettingDescriptor
                {
                    Name = "VirtoCommerce.Payment.DefaultManualPaymentMethod.ExampleSetting",
                    GroupName = "Payment|DefaultManualPaymentMethod",
                    ValueType = SettingValueType.ShortText
                };

                public static IEnumerable<SettingDescriptor> AllSettings
                {
                    get
                    {
                        yield return ExampleSetting;
                    }
                }
            }

            public static IEnumerable<SettingDescriptor> AllSettings => General.AllSettings.Concat(DefaultManualPaymentMethod.AllSettings);
        }
    }
}
