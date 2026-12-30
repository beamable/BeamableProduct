using Beamable.Common.Content;
using Beamable.Content;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace tests.ContentFieldModelTests;

/// <summary>
/// A frozen copy of TypeFieldInfoReflectionCache.GetFieldInfos as it was before the field rules
/// moved into ContentFieldConvention and the SmallerJSON type model.
///
/// Do not improve this code. It is the reference the parity tests compare the new code with,
/// mistakes included. The only changes from the original are that it keeps no cache, and that it
/// returns plain records instead of FieldInfoWrapper.
/// </summary>
public static class LegacyFieldInfoAlgorithm
{
	public class LegacyField
	{
		public FieldInfo RawField;
		public string SerializedName;
		public string FieldName;
		public List<string> FormerlySerializedAs;
		public Type FieldType;
	}

	private static LegacyField CreateWrapper(string serializedName, FieldInfo rawField, string backingFieldName,
	                                         List<string> formerlySerializedAs)
	{
		var result = new LegacyField { FieldType = rawField.FieldType, SerializedName = serializedName, RawField = rawField };
		if (string.IsNullOrWhiteSpace(backingFieldName))
		{
			result.FieldName = serializedName;
			result.FormerlySerializedAs = formerlySerializedAs;
		}
		else
		{
			result.FieldName = backingFieldName;
			var oldFieldAsBackup = new List<string>(formerlySerializedAs);
			oldFieldAsBackup.Add(serializedName);
			result.FormerlySerializedAs = oldFieldAsBackup;
		}

		return result;
	}

	public static List<LegacyField> GetFieldInfos(Type type, bool withIgnoredFields = false)
	{
		LegacyField CreateFieldWrapper(FieldInfo field)
		{
			var attr = field.GetCustomAttribute<ContentFieldAttribute>();
			string serializedName;
			string backingField = null;
			var formerlySerializedAs = new List<string>();
			if (attr != null && !string.IsNullOrEmpty(attr.SerializedName))
			{
				serializedName = attr.SerializedName;
			}
			else if (field.Name.StartsWith("<") && field.Name.Contains('>'))
			{
				int endIndex = 1;
				for (; endIndex < field.Name.Length; endIndex++)
				{
					if (field.Name[endIndex] == '>')
					{
						break;
					}
				}

				serializedName = field.Name.Substring(1, endIndex - 1);
				backingField = $"<{serializedName}>k__BackingField";
			}
			else
			{
				serializedName = field.Name;
			}

			if (attr != null && attr.FormerlySerializedAs != null)
			{
				for (var index = 0; index < attr.FormerlySerializedAs.Length; index++)
				{
					formerlySerializedAs.Add(attr.FormerlySerializedAs[index]);
				}
			}
			else
			{
				var formerlySerializedAttrs = field.GetCustomAttributes<UnityEngine.Serialization.FormerlySerializedAsAttribute>();
				foreach (var formerlyAttr in formerlySerializedAttrs)
				{
					if (!string.IsNullOrEmpty(formerlyAttr.oldName))
					{
						formerlySerializedAs.Add(formerlyAttr.oldName);
					}
				}
			}

			return CreateWrapper(serializedName, field, backingField, formerlySerializedAs);
		}

		bool TryGetAllPrivateFields(Type currentType, out FieldInfo[] infos)
		{
			infos = null;
			var shouldSkip = currentType == null;
			shouldSkip |= currentType == typeof(System.Object);
			shouldSkip |= currentType == typeof(ScriptableObject);
			shouldSkip |= currentType == typeof(ContentObject);

			// XXX: Revisit this check when we allow customers to only implement IContentObject instead of subclass ContentObject
			shouldSkip |= currentType.BaseType == typeof(System.Object) &&
			              currentType.GetInterfaces().Contains(typeof(IContentObject));
			if (shouldSkip)
			{
				return false;
			}

			// private fields are only available via reflection on the target type, and any base type fields will need to be gathered by manually walking the type tree.
			var privateFields = currentType
			                    .GetFields(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly).ToList();
			for (int i = privateFields.Count - 1; i >= 0; i--)
			{
				if (privateFields[i].GetCustomAttribute(typeof(SerializeField)) == null &&
				    privateFields[i].GetCustomAttribute(typeof(ContentFieldAttribute)) == null)
				{
					privateFields.RemoveAt(i);
				}
			}

			if (TryGetAllPrivateFields(currentType.BaseType, out var extraInfos))
			{
				privateFields.AddRange(extraInfos);
			}

			infos = privateFields.ToArray();
			return true;
		}

		var listOfPublicFields = type.GetFields(BindingFlags.Public | BindingFlags.Instance).Where(field =>
			field.GetCustomAttribute<NonSerializedAttribute>() == null &&
			!typeof(Delegate).IsAssignableFrom(field.FieldType)).ToList();

		if (!TryGetAllPrivateFields(type, out var privateFieldInfos))
		{
			return new List<LegacyField>();
		}

		var serializableFields = listOfPublicFields.Union(privateFieldInfos).ToList();
		var notIgnoredFields = serializableFields.Where(field => field.GetCustomAttribute<IgnoreContentFieldAttribute>() == null);

		var serializableFieldsWrapper = serializableFields.Select(CreateFieldWrapper);
		var notIgnoredFieldsWrapper = notIgnoredFields.Select(CreateFieldWrapper);
		serializableFieldsWrapper = serializableFieldsWrapper.OrderBy(n => n.SerializedName.ToString());
		notIgnoredFieldsWrapper = notIgnoredFieldsWrapper.OrderBy(n => n.SerializedName.ToString());

		return withIgnoredFields ? serializableFieldsWrapper.ToList() : notIgnoredFieldsWrapper.ToList();
	}
}
