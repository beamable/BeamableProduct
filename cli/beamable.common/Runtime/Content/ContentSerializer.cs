using Beamable.Content;
// Promise library
using Beamable.Serialization.SmallerJSON;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
// pull into common
using UnityEngine;
using UnityEngine.AddressableAssets;
using Object = System.Object;

// stub out

namespace Beamable.Common.Content
{
	
#if UNITY_6000_7_OR_NEWER
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public abstract class ContentSerializer<TContentBase>
	{

		private ReadOnlyCollection<TypeFieldInfoReflectionCache.FieldInfoWrapper> GetFieldInfos(Type type,
			bool useIgnoreField = false)
		{
			return ContentTypeReflectionCache.Instance.GetTypeFieldsCache().GetFieldInfos(type, useIgnoreField);
		}
 		protected string GetNullStringForType(Type argType)
		{
			if (typeof(IList).IsAssignableFrom(argType))
			{
				return "[]";
			}

			if (!typeof(string).IsAssignableFrom(argType) && argType.GetCustomAttribute<System.SerializableAttribute>() != null)
			{
				try
				{

					// if the type is nullable, return the string "null"...

					// the type may be a nullable type, which means the default instance will be null, which we don't want...
					argType = Nullable.GetUnderlyingType(argType) ?? argType;
					var defaultInstance = Activator.CreateInstance(argType);
					return SerializeArgument(defaultInstance, argType);
				}
				catch (MissingMethodException)
				{
					return "null";
				}
			}

			return "null";
		}

		protected string SerializeArgument(object arg, Type argType)
		{
			var writer = new JsonStringWriter();
			WriteArgument(writer, arg, argType);
			return writer.ToString();
		}

		/// <summary>
		/// Write one value into the document of <paramref name="writer"/>. The values inside it are
		/// written into the same document, instead of each into a text of its own that is then copied.
		///
		/// The text that is written feeds the content checksums, so it must not change by a single character.
		/// Values are handed to the writer as <see cref="object"/>, which writes them by the rules of
		/// <see cref="Json.Serialize(object, StringBuilder)"/>.
		/// </summary>
		private void WriteArgument(JsonStringWriter writer, object arg, Type argType)
		{
			// JSONUtility will serialize objects correctly, but doesn't handle primitives well.
			if (arg == null)
			{
				writer.Raw(GetNullStringForType(argType));
				return;
			}

			switch (arg)
			{
				/* MAP TYPES... */
				case IDictionary dictionary:
					var arrayDict = new ArrayDict();
					var dictionaryEnumerator = dictionary.GetEnumerator();
					while (dictionaryEnumerator.MoveNext())
					{
						var key = dictionaryEnumerator.Key?.ToString();
						var value = dictionaryEnumerator.Value;
						if (!string.IsNullOrEmpty(key))
						{
							arrayDict.Add(key, value);
						}
					}
					writer.Value((object)arrayDict);
					return;
				/* ARRAY TYPES... */
				case IList arr:
					writer.BeginArray();
					foreach (var elem in arr)
					{
						WriteArgument(writer, elem, elem?.GetType() ?? typeof(void));
					}
					writer.EndArray();
					return;

				/* PRIMITIVE TYPES... */
				case Enum e:
					writer.Value((object)arg.ToString());
					return;
				case bool b:
				case long l:
				case string s:
				case double d:
				case float f:
				case decimal dec:
				case short sh:
				case byte by:
				case int i:
					writer.Value(arg);
					return;
				case char c:
					writer.Value((object)(int)c);
					return;

				/* SPECIAL TYPES... */
				case IContentRef contentRef:
#if BEAMABLE_LEGACY_CONTENT_REFS
					writer.Value((object)new ArrayDict
					{
						{"id", contentRef.GetId()}
					});
#else
					writer.Value((object)contentRef.GetId());
#endif
					return;

				case AssetReference addressable:
					writer.BeginObject();
					writer.Key("referenceKey").Value((object)(addressable.AssetGUID ?? ""));
					writer.Key("subObjectName").Value((object)(addressable.SubObjectName ?? ""));
					writer.EndObject();
					return;

				default:

					if (argType.IsPrimitive)
					{
						writer.Value(arg);
						return;
					}
					/*
					 * We can't use the JsonUtility.ToJson because we can't override certain types,
					 *  like optionals, addressables, links or refs.
					 */
					var fields = GetFieldInfos(argType);
					if (RepeatsFieldName(argType, fields))
					{
						WriteFieldsWithRepeatedNames(writer, arg, fields);
						return;
					}

					writer.BeginObject();
					foreach (var field in fields)
					{
						var fieldValue = field.GetValue(arg);
						var fieldType = field.FieldType;


						CheckNullable(fieldType, fieldValue, out fieldType, out fieldValue, out var shouldSkip);
						if (shouldSkip)
						{
							continue;
						}


						if (fieldValue is Optional optional)
						{
							if (optional.HasValue)
							{
								fieldValue = optional.GetValue();
								fieldType = optional.GetOptionalType();
							}
							else
							{
								continue; // skip field.
							}
						}

						writer.Key(field.SerializedName);
						WriteArgument(writer, fieldValue, fieldType);
					}

					writer.EndObject();
					return;
			}
		}

		private static readonly ConcurrentDictionary<Type, bool> _repeatsFieldName = new ConcurrentDictionary<Type, bool>();

		/// <summary>
		/// Whether two fields of the type are written under one name. That is found once for each type.
		/// </summary>
		private static bool RepeatsFieldName(Type type, ReadOnlyCollection<TypeFieldInfoReflectionCache.FieldInfoWrapper> fields)
		{
			if (_repeatsFieldName.TryGetValue(type, out var known))
			{
				return known;
			}

			var names = new HashSet<string>();
			var repeats = false;
			foreach (var field in fields)
			{
				if (!names.Add(field.SerializedName))
				{
					repeats = true;
					break;
				}
			}

			_repeatsFieldName[type] = repeats;
			return repeats;
		}

		/// <summary>
		/// The fields of an object where two fields share a name. The name is written once, at the place
		/// of the first of them and with the value of the last. A writer that goes forward only cannot
		/// do that, so the values are collected first. Such types are rare.
		/// </summary>
		private void WriteFieldsWithRepeatedNames(JsonStringWriter writer, object arg, ReadOnlyCollection<TypeFieldInfoReflectionCache.FieldInfoWrapper> fields)
		{
			var dict = new ArrayDict();
			foreach (var field in fields)
			{
				var fieldValue = field.GetValue(arg);
				var fieldType = field.FieldType;

				CheckNullable(fieldType, fieldValue, out fieldType, out fieldValue, out var shouldSkip);
				if (shouldSkip)
				{
					continue;
				}

				if (fieldValue is Optional optional)
				{
					if (optional.HasValue)
					{
						fieldValue = optional.GetValue();
						fieldType = optional.GetOptionalType();
					}
					else
					{
						continue; // skip field.
					}
				}

				var fieldJson = SerializeArgument(fieldValue, fieldType);
				dict.Add(field.SerializedName, new PropertyValue { rawJson = fieldJson });
			}

			writer.Value((object)dict);
		}

		protected object DeserializeResult(object preParsedValue, Type type, StringBuilder stringBuilder)
		{
			if (typeof(Optional).IsAssignableFrom(type))
			{
				var optional = (Optional)Activator.CreateInstance(type);

				if (preParsedValue == null)
				{
					optional.HasValue = false;
				}
				else
				{
					bool skip = preParsedValue is ArrayDict dict &&
								dict.TryGetValue(nameof(optional.HasValue), out var hasValueObj) && hasValueObj is bool hasValue
								&& !hasValue;

					if (!skip)
					{
						var value = DeserializeResult(preParsedValue, optional.GetOptionalType(), stringBuilder);
						if (!optional.GetOptionalType().IsAssignableFrom(value?.GetType()))
						{
							value = Activator.CreateInstance(optional.GetOptionalType());
						}
						optional.SetValue(value);
					}
				}

				return optional;
			}

			if (typeof(Unit).IsAssignableFrom(type))
			{
				return PromiseBase.Unit;
			}

			if (preParsedValue == null)
			{
				return null;
			}

			bool TryGetElementType(IList list, Type baseType, out Type elementType)
			{

				var hasMatchingType = baseType.GenericTypeArguments.Length == 1;
				if (hasMatchingType)
				{
					elementType = baseType.GenericTypeArguments[0];
					return true;
				}

				var hasBaseType = baseType.BaseType != typeof(Object);
				if (hasBaseType)
				{
					return TryGetElementType(list, baseType.BaseType, out elementType);
				}

				if (list.Count > 0)
				{
					var elemType = list[0].GetType();
					elementType = elemType;
					return true;
				}
				else
				{
					elementType = null;
					return true;
				}
			}

			IContentRef contentRef;
			IContentLink contentLink;
			type = Nullable.GetUnderlyingType(type) ?? type;
			if (typeof(Enum).IsAssignableFrom(type))
			{
				switch (preParsedValue)
				{
					case string stringEnumValue:
						return Enum.Parse(type, stringEnumValue);
					case long longEnumValue:
						return Enum.ToObject(type, (int)longEnumValue);
				}
			}
			switch (preParsedValue)
			{
				/* REFERENCE TYPES */
				case ArrayDict linkDict when typeof(IContentLink).IsAssignableFrom(type):
					contentLink = (IContentLink)Activator.CreateInstance(type);
					object linkId = "";
					linkDict.TryGetValue("id", out linkId);
					contentLink.SetId(linkId?.ToString() ?? "");
					contentLink.OnCreated();
					return contentLink;
				case ArrayDict referenceDict when typeof(IContentRef).IsAssignableFrom(type):
					contentRef = (IContentRef)Activator.CreateInstance(type);
					object id = "";
					referenceDict.TryGetValue("id", out id);
					contentRef.SetId(id?.ToString() ?? "");
					return contentRef;
				case string linkString when typeof(IContentLink).IsAssignableFrom(type):
					contentLink = (IContentLink)Activator.CreateInstance(type);
					contentLink.SetId(linkString ?? "");
					contentLink.OnCreated();
					return contentLink;
				case string refString when typeof(IContentRef).IsAssignableFrom(type):
					contentRef = (IContentRef)Activator.CreateInstance(type);
					contentRef.SetId(refString ?? "");
					return contentRef;

				/* PRIMITIVES TYPES */
				case string _:
					return preParsedValue;
				// a number or a bool from the parser is converted as it is. It used to be written to
				// text and parsed again first, which gave the same value.
				// a whole number above long.MaxValue comes from the parser as a ulong.
				case float _:
				case long _:
				case ulong _:
				case bool _:
					return Convert.ChangeType(preParsedValue, type);
				case double number:
#if !BEAMABLE_JSON_ALLOW_NAN
					if (double.IsNaN(number) || double.IsInfinity(number))
					{
						// content never holds these values, because they cannot be written. See Json.Serialize.
						throw new CannotSerializeException("Beamable cannot serialize values that are NaN.");
					}
#endif
					return Convert.ChangeType(preParsedValue, type);
				case int number:
					if (type == typeof(Char))
					{
						return (char)number;
					}
					return Convert.ChangeType(preParsedValue, type);


				case ArrayDict dictionary when typeof(IDictionaryWithValue).IsAssignableFrom(type):

					IList GetList(string fieldName, Type t, object ins)
					{
						if (t == typeof(object)) return null;
						var field = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
						if (field == null)
						{
							return GetList(fieldName, t.BaseType, ins);
						}
						return (IList)field.GetValue(ins);
					}

					var dictInst = (IDictionaryWithValue)Activator.CreateInstance(type);

					foreach (var kvp in dictionary)
					{
						var convertedValue = DeserializeResult(kvp.Value, dictInst.ValueType, stringBuilder);
						dictInst.Add(kvp.Key, convertedValue);
					}

					return dictInst;
				case IList list when type.IsArray:
					var output = (IList)Activator.CreateInstance(type, new object[] { list.Count });
					var fieldType = type.GetElementType();
					for (var index = 0; index < list.Count; index++)
					{
						output[index] = DeserializeResult(list[index], fieldType, stringBuilder);
					}

					return output;

				case IList list when TryGetElementType(list, type, out var listElementType):

					var countConstructor = type.GetConstructor(new[] { typeof(int) });
					var hasCountConstructor = countConstructor != null;

					var listInstance = hasCountConstructor
					   ? Activator.CreateInstance(type, list.Count)
					   : Activator.CreateInstance(type);
					var outputList = (IList)listInstance;
					if (list.Count > 0 && listElementType == null)
					{
						throw new Exception($"Unable to deserialize list element type. {type}");
					}

					foreach (var elem in list)
					{
						var elemValue = DeserializeResult(elem, listElementType, stringBuilder);
						outputList.Add(elemValue);
					}

					return outputList;

				case ArrayDict assetDict when typeof(AssetReference).IsAssignableFrom(type):
					object guid = "";
					assetDict.TryGetValue("referenceKey", out guid);
					var assetRef = (AssetReference)Activator.CreateInstance(type, guid);
					if (assetDict.TryGetValue("subObjectName", out var subKey))
					{
						assetRef.SubObjectName = subKey.ToString();
					}

					return assetRef;
				case ArrayDict dict:
					var fields = GetFieldInfos(type, true);
					var instance = Activator.CreateInstance(type);
					foreach (var field in fields)
					{
						if (!field.TryGetPropertyForField(dict.Keys, out string key))
						{
							if (typeof(Optional).IsAssignableFrom(field.FieldType))
							{
								var optional = Activator.CreateInstance(field.FieldType);
								field.TrySetValue(instance, optional);
							}
							continue;
						}
						if (!dict.TryGetValue(key, out var dictValue))
						{
							continue;
						}
						object fieldValue = DeserializeResult(dictValue, field.FieldType, stringBuilder);
						field.TrySetValue(instance, fieldValue);
					}

					return instance;
				default:
					throw new Exception($"Cannot deserialize type [{type.Name}]");
			}
		}

		[Obsolete("content serializer options are no longer supported.")]
		public string SerializeProperties<TContent>(TContent content, ContentSerializerOptions options)
			where TContent : IContentObject =>
			SerializeProperties(content);

		/// <summary>
		/// returns only the {} representing the properties object
		/// </summary>
		/// <param name="content"></param>
		/// <typeparam name="TContent"></typeparam>
		/// <returns></returns>
		public string SerializeProperties<TContent>(TContent content)
		   where TContent : IContentObject

		{
			var writer = new JsonStringWriter();
			WriteProperties(writer, content);
			return writer.ToString();
		}

		private void WriteProperties(JsonStringWriter writer, IContentObject content)
		{

			var fields = GetFieldInfos(content.GetType())
			   .ToDictionary(f => f.SerializedName);
			writer.BeginObject();

			foreach (var kvp in fields)
			{
				var fieldName = kvp.Key;
				var fieldInfo = kvp.Value;
				var fieldType = kvp.Value.RawField.FieldType;
				var fieldValue = fieldInfo.RawField.GetValue(content);

				if (fieldValue is ISerializationCallbackReceiver receiver)
					receiver.OnBeforeSerialize();

				switch (fieldValue)
				{
					case IList list when
					  (list.GetType().GetGenericArguments().Length == 1 && typeof(IContentLink).IsAssignableFrom(list.GetType().GetGenericArguments()[0])) ||
					  (list.GetType().IsArray && typeof(IContentLink).IsAssignableFrom(list.GetType().GetElementType())):
						var linkSet = new string[list.Count];
						for (var i = 0; i < list.Count; i++)
						{
							var link = (IContentLink)list[i];
							linkSet[i] = link.GetId();
						}
						writer.Key(fieldName).BeginObject().Key("$links").Value((object)linkSet).EndObject();
						break;

					case IContentLink link:
						writer.Key(fieldName).BeginObject().Key("$link").Value((object)link.GetId()).EndObject();
						break;
					case null when typeof(Optional).IsAssignableFrom(fieldType):
						continue;
					default: // data block.
						if (fieldValue is Optional optional)
						{
							if (optional.HasValue)
							{
								fieldValue = optional.GetValue();
								fieldType = optional.GetOptionalType();
							}
							else
							{
								continue;
							}
						}
						
						if (fieldValue == null && typeof(AssetReference).IsAssignableFrom(fieldType))
						{
							fieldValue = new AssetReference();
						}

						CheckNullable(fieldType, fieldValue, out fieldType, out fieldValue, out var shouldSkip);
						if (shouldSkip)
						{
							continue;
						}
						writer.Key(fieldName).BeginObject().Key("data");
						WriteArgument(writer, fieldValue, fieldType);
						writer.EndObject();
						break;
				}
			}

			writer.EndObject();
		}

		private static void CheckNullable(Type fieldType, object fieldValue, out Type outputFieldType, out object outputFieldValue, out bool shouldSkip)
		{
			outputFieldValue = fieldValue;
			outputFieldType = fieldType;
			shouldSkip = false;
			var nullableBaseType = Nullable.GetUnderlyingType(fieldType);
			if (nullableBaseType != null)
			{
				var hasValueProp = fieldType.GetProperty(nameof(Nullable<int>.HasValue),
														 BindingFlags.Public | BindingFlags.Instance);
				var hasValue = fieldValue != null && (bool)(hasValueProp?.GetValue(fieldValue) ?? false);
				if (hasValue)
				{
					var getValueProp =
						fieldType.GetProperty(nameof(Nullable<int>.Value),
											  BindingFlags.Public | BindingFlags.Instance);
					outputFieldValue = getValueProp?.GetValue(fieldValue);
					outputFieldType = nullableBaseType;
				}
				else
				{
					shouldSkip = true;
				}
			}
		}

		/// <summary>
		/// Returns the {id: 1, version: 1, properties: {}} json model.
		/// </summary>
		/// <param name="content"></param>
		/// <typeparam name="TContent"></typeparam>
		/// <returns></returns>
		public string Serialize<TContent>(TContent content)
		   where TContent : IContentObject, new()
		{
			var writer = new JsonStringWriter();
			writer.BeginObject();
			writer.Key("id").Value((object)content.Id);
			writer.Key("version").Value((object)(content.Version ?? ""));

			if (content is ISerializationCallbackReceiver receiver)
				receiver.OnBeforeSerialize();

			writer.Key("properties");
			WriteProperties(writer, content);
			writer.EndObject();

			return writer.ToString();
		}

		protected abstract TContent CreateInstance<TContent>() where TContent : TContentBase, IContentObject, new();
		protected abstract TContentBase CreateInstanceWithType(Type type);
		public TContentBase DeserializeByType(string json, Type contentType, bool disableExceptions = false)
		{
			var deserializedResult = Json.Deserialize(json);
			var root = deserializedResult as ArrayDict;
			if (root == null) throw new ContentDeserializationException(json);
			var instance = CreateInstanceWithType(contentType);
			return (TContentBase)BaseConvertType(root, disableExceptions, instance as IContentObject, contentType, out _);
			
		}
		public TContent Deserialize<TContent>(string json, bool disableExceptions = false)
		   where TContent : TContentBase, IContentObject, new()
		{
			var deserializedResult = Json.Deserialize(json);
			var root = deserializedResult as ArrayDict;
			if (root == null) throw new ContentDeserializationException(json);

			return ConvertItem<TContent>(root, disableExceptions);
		}

		public IContentObject DeserializeFromCli(string json, IContentObject instanceToDeserialize, string instanceId, out SchemaDifference schemaIsDifferent, bool disableExceptions = false)
		{
			var deserializedResult = Json.Deserialize(json);
			var root = deserializedResult as ArrayDict;
			if (root == null) throw new ContentDeserializationException(json);
			var type = ContentTypeReflectionCache.Instance.GetTypeFromId(instanceId);

			return BaseConvertType(root, disableExceptions, instanceToDeserialize, type, out schemaIsDifferent, instanceId);
		}

		public TContent ConvertItem<TContent>(ArrayDict root, bool disableExceptions = false)
		   where TContent : TContentBase, IContentObject, new()
		{
			var instance = CreateInstance<TContent>();
			return (TContent)BaseConvertType(root, disableExceptions, instance,  typeof(TContent), out _);
		}

		private IContentObject BaseConvertType(ArrayDict root, bool disableExceptions, IContentObject instance, Type contentType, out SchemaDifference schemaIsDifferent, string itemId = null)
		{
			schemaIsDifferent = SchemaDifference.None;
			var fields = GetFieldInfos(instance.GetType(), true);

			var id = itemId ?? root["id"].ToString();

			// the id may be a former name. We should always prefer to use the latest name based on the actual type of data being deserialized.
			if (!ContentTypeReflectionCache.Instance.TryGetName(contentType, out string typeName))
			{
				typeName = ContentTypeReflectionCache.GetTypeNameFromId(id);
			}
			
			var name = ContentTypeReflectionCache.GetContentNameFromId(id);
			if (!string.IsNullOrEmpty(itemId))
			{
				name = itemId.Substring(typeName.Length + 1);
			}
			
			
			id = string.Join(".", typeName, name);

			var version = root.TryGetValue("version", out var rootVersion) ? rootVersion.ToString() : "";

			var properties = root["properties"] as ArrayDict;
			instance.SetIdAndVersion(id, version);
			var stringBuilder = new StringBuilder();

			// track all the keys in the json. If we visit them, we'll remove them. 
			// if any are left over, then the schema is different. 
			var jsonPropertyKeys = new HashSet<string>();
			if (properties != null)
			{
				foreach (var kvp in properties)
				{
					jsonPropertyKeys.Add(kvp.Key);
				}
			}

			foreach (var field in fields)
			{
				if (!field.TryGetPropertyForField(properties.Keys, out string key))
				{
					bool isOptional = typeof(Optional).IsAssignableFrom(field.FieldType);
					if (isOptional)
					{
						var optional = Activator.CreateInstance(field.FieldType);
						field.TrySetValue(instance, optional);
					}
					
					bool isIgnored = field.RawField.GetCustomAttribute<IgnoreContentFieldAttribute>() != null;
					if (!isOptional && !isIgnored)
					{
						schemaIsDifferent |= SchemaDifference.MissingFieldsInJson;
					}
					continue;
				}
				
				jsonPropertyKeys.Remove(key);

				if (!properties.TryGetValue(key, out var property))
				{
					if (typeof(Optional).IsAssignableFrom(field.FieldType))
					{
						var optional = Activator.CreateInstance(field.FieldType);
						field.TrySetValue(instance, optional);
					}
				}

				if (property is ArrayDict propertyDict)
				{
					if (propertyDict.TryGetValue("data", out var dataValue))
					{
						try
						{
							var hackResult = DeserializeResult(dataValue, field.FieldType, stringBuilder);
							field.TrySetValue(instance, hackResult);
							if (hackResult is ISerializationCallbackReceiver rec &&
							    !(hackResult is IIgnoreSerializationCallbacks))
								rec.OnAfterDeserialize();
						}
						catch (Exception e)
						{
							if (!disableExceptions)
							{
								Debug.LogError($"Failed to deserialize field. type=[{contentType.Name}] field-name=[{field.SerializedName}] field-type=[{field.FieldType}] data=[{dataValue}] exception-type=[{e?.GetType().Name}] exception-message=[{e?.Message}] exception-stack=[{e?.StackTrace}]");
								throw;
							}
							else
							{
								instance.ContentException = new ContentCorruptedException(e.Message);
								Debug.LogError($"[{name}] file is corrupted. Repair content before publish. Failed to deserialize field. type=[{contentType.Name}] exception=[{e.Message}]");
							}
						}
					}

					if (propertyDict.TryGetValue("$link", out var linkValue) || propertyDict.TryGetValue("link", out linkValue))
					{
						bool isContentLink = typeof(IContentLink).IsAssignableFrom(field.FieldType);
						bool isContentRef = !isContentLink && typeof(IContentRef).IsAssignableFrom(field.FieldType);
						string fieldId = linkValue.ToString() ?? string.Empty;
						if (isContentLink)
						{
							var link = (IContentLink)Activator.CreateInstance(field.FieldType);
							link.SetId(fieldId);
							link.OnCreated();
							field.TrySetValue(instance, link);
						}
						else if (isContentRef)
						{
							var contentRef = (IContentRef)Activator.CreateInstance(field.FieldType);
							contentRef.SetId(fieldId);
							field.TrySetValue(instance, contentRef);
						}
						else
						{
							throw new Exception(
								$"Cannot deserialize a link into a field that isnt a link field=[{field.SerializedName}] type=[{field.FieldType}]");
						}
					}

					if (propertyDict.TryGetValue("$links", out var linksValue) ||
					    propertyDict.TryGetValue("links", out linksValue))
					{

						var set = (IList<object>)linksValue;
						var links = Activator.CreateInstance(field.FieldType, set.Count);

						var linkList = (IList)links;
						Type elemType;
						if (field.FieldType.IsArray)
						{
							elemType = field.FieldType.GetElementType();
						}
						else if (field.FieldType.GenericTypeArguments.Length == 1)
						{
							elemType = field.FieldType.GenericTypeArguments[0];
						}
						else
						{
							throw new Exception("Unknown link list type");
						}

						for (var i = 0; i < set.Count; i++)
						{
							var elem = (IContentLink)Activator.CreateInstance(elemType);
							elem.SetId(set[i].ToString());
							elem.OnCreated();

							if (linkList.Count <= i)
							{
								linkList.Add(elem);
							}
							else
							{
								linkList[i] = elem;

							}
						}

						field.TrySetValue(instance, links);

					}
				}
			}
			
			// If there are extra keys in the JSON that aren't in the class, the schema is different
			if (jsonPropertyKeys.Count > 0)
			{
				schemaIsDifferent |= SchemaDifference.UnknownFieldsInJson;
			}
			
			if (instance is ISerializationCallbackReceiver receiver)
				receiver.OnAfterDeserialize();

			return instance;
		}
	}

	public class ContentSerializerOptions
	{
		public bool SortProperties { get; set; }
	}
	
	[System.Serializable]
	public class PropertyValue : IRawJsonProvider
	{
		public string rawJson;

		public string ToJson()
		{
			return rawJson;
		}
	}
	
	[Flags]
	public enum SchemaDifference
	{
		None = 0,
		MissingFieldsInJson = 1 << 0,
		UnknownFieldsInJson = 1 << 1,
	};
}
