#if UNITY_2018_1_OR_NEWER || BEAMABLE_ENABLE_UNITY_SERIALIZATION_TYPES
#define BEAMABLE_ENABLE_UNITY_SERIALIZATION_TYPES
#endif

using Beamable.Common.Pooling;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
#if BEAMABLE_ENABLE_UNITY_SERIALIZATION_TYPES
using UnityEngine;
#endif

namespace Beamable.Serialization
{
	public partial class JsonSerializable
	{

		/// <summary>
		/// Class <c>JsonSaveStream</c> is an IStreamSerializer for JsonSerializable
		/// Provides serialization of ISerializable objects to json strings
		/// </summary>
		public class JsonSaveStream : ClassPool<JsonSaveStream>, IStreamSerializer
		{
			private StringBuilderPool.PooledStringBuilder _pooledBuilder;
			private StringBuilder _builder;
			private JsonType _jsonType;

			public enum JsonType
			{
				None, Array, Object
			}

			public void Init(JsonType jsonType = JsonType.None)
			{
				_pooledBuilder = StringBuilderPool.LargeStaticPool.Spawn();
				_builder = _pooledBuilder.Builder;
				_jsonType = jsonType;
				switch (_jsonType)
				{
					case JsonType.Array:
						StartArray();
						break;
					case JsonType.Object:
						StartObject();
						break;
				}
			}

			public void Conclude()
			{
				switch (_jsonType)
				{
					case JsonType.Array:
						EndArray();
						break;
					case JsonType.Object:
						EndObject();
						break;
					case JsonType.None:
						TrimComma();
						break;
				}
			}

			// We make this public so that things can use the string builder directly instead of needing to do another allocation
			public StringBuilder InternalStringBuilder
			{
				get { return _builder; }
			}

			public override string ToString()
			{
				return _builder.ToString();
			}

			public override void OnRecycle()
			{
				_builder = null;
				if (_pooledBuilder != null)
					_pooledBuilder.Dispose();
				_pooledBuilder = null;
			}


			// No-ops, we don't retain knowledge of what we have serialized.
			public object GetValue(string key) { return null; }
			public bool HasKey(string key) { return false; }

			public void SetValue(string key, object value)
			{
				SerializeAny(key, value);
			}

			public bool isSaving { get { return true; } }
			public bool isLoading { get { return !isSaving; } }

			public ListMode Mode { get { return ListMode.kRead; } }

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void StartObject()
			{
				_builder.Append('{');
			}

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void TrimComma()
			{
				if (_builder[_builder.Length - 1] == ',')
					_builder.Length -= 1;
			}

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void EndObject()
			{
				TrimComma();
				_builder.Append('}');
			}

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendSeperator()
			{
				_builder.Append(',');
			}

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void StartArray()
			{
				_builder.Append('[');
			}

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void EndArray()
			{
				TrimComma();
				_builder.Append(']');
			}

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendKey(string key)
			{
				if (key != null)
				{
					// the key is escaped like any other string. Characters outside ASCII stay as they are.
					SmallerJSON.Json.AppendString(_builder, key, false);
					_builder.Append(':');
				}
			}

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendNull()
			{
				_builder.Append("null");
				AppendSeperator();
			}

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendBooleanValue(bool value)
			{
				_builder.Append(value ? "true" : "false");
				AppendSeperator();
			}

			// StringBuilder allocated a considerable amount of garbage or int types, but when all else fails... it can append anything...
			protected void AppendValueUsingStringBuilder<T>(T val)
			{
				_builder.Append(val);
				AppendSeperator();
			}

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendNumericValue(ulong number) { SmallerJSON.Json.AppendNumber(_builder, number); AppendSeperator(); }

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendNumericValue(long number) { SmallerJSON.Json.AppendNumber(_builder, number); AppendSeperator(); }

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendNumericValue(uint number) { SmallerJSON.Json.AppendNumber(_builder, number); AppendSeperator(); }

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendNumericValue(int number) { SmallerJSON.Json.AppendNumber(_builder, number); AppendSeperator(); }

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendNumericValue(ushort number) { SmallerJSON.Json.AppendNumber(_builder, number); AppendSeperator(); }

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendNumericValue(short number) { SmallerJSON.Json.AppendNumber(_builder, number); AppendSeperator(); }

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendNumericValue(byte number) { SmallerJSON.Json.AppendNumber(_builder, number); AppendSeperator(); }

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendNumericValue(float number) { SmallerJSON.Json.AppendNumber(_builder, number); AppendSeperator(); }

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendNumericValue(double number) { SmallerJSON.Json.AppendNumber(_builder, number); AppendSeperator(); }

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			protected void AppendStringValue(string value)
			{
				if (value == null)
				{
					AppendNull();
				}
				else
				{
					// the quote, the backslash and the control characters are escaped.
					// Characters outside ASCII stay as they are.
					SmallerJSON.Json.AppendString(_builder, value, false);
					AppendSeperator();
				}
			}

			protected void AppendStringValue(StringBuilder value)
			{
				if (value == null)
				{
					AppendNull();
				}
				else
				{
					_builder.Append('"');
					for (int i = 0; i < value.Length; ++i)
					{
						char c = value[i];
						AppendEscapedCharacter(c);
					}
					_builder.Append('"');
					AppendSeperator();
				}
			}

			protected void AppendEscapedCharacter(char c)
			{
				switch (c)
				{
					case '"':
						_builder.Append("\\\"");
						break;
					case '\\':
						_builder.Append("\\\\");
						break;
					case '\b':
						_builder.Append("\\b");
						break;
					case '\f':
						_builder.Append("\\f");
						break;
					case '\n':
						_builder.Append("\\n");
						break;
					case '\r':
						_builder.Append("\\r");
						break;
					case '\t':
						_builder.Append("\\t");
						break;
					default:
						if (c < 32)
						{
							// JSON does not allow a control character as it is inside a string.
							_builder.Append("\\u");
							_builder.Append(((int)c).ToString("x4"));
						}
						else
						{
							// characters outside ASCII stay as they are.
							_builder.Append(c);
						}
						break;
				}
			}


			public bool SerializeNestedJson(string key, ref JsonString jsonString)
			{
				// don't serialize the field at all if the json is null.
				if (jsonString == null) return true; 
				
				AppendKey(key);
				_builder.Append(jsonString.Json);
				AppendSeperator();
				return true;
			}

			public bool Serialize(string key, ref IDictionary<string, object> target)
			{
				Dictionary<string, object> asTarget = target as Dictionary<string, object>;
				if (asTarget != null)
					return SerializeDictionary(key, ref asTarget);

				// any other dictionary, such as the ArrayDict that a load stream reads, and null.
				AppendKey(key);
				if (target == null)
				{
					AppendNull();
					return true;
				}

				StartObject();
				foreach (var entry in target)
				{
					SerializeAny(entry.Key, entry.Value);
				}

				EndObject();
				AppendSeperator();
				return true;
			}

			public bool Serialize(string key, ref bool target)
			{
				AppendKey(key);
				AppendBooleanValue(target);
				return true;
			}

			public bool Serialize(string key, ref bool? target)
			{
				AppendKey(key);
				if (target.HasValue)
					AppendBooleanValue(target.Value);
				else
					AppendNull();
				return true;
			}

			public bool Serialize(string key, ref int target)
			{
				AppendKey(key);
				AppendNumericValue(target);
				return true;
			}

			public bool Serialize(string key, ref int? target)
			{
				AppendKey(key);
				if (target.HasValue)
					AppendNumericValue(target.Value);
				else
					AppendNull();
				return true;
			}

			public bool Serialize(string key, ref long target)
			{
				AppendKey(key);
				AppendNumericValue(target);
				return true;
			}

			public bool Serialize(string key, ref long? target)
			{
				AppendKey(key);
				if (target.HasValue)
					AppendNumericValue(target.Value);
				else
					AppendNull();
				return true;
			}

			public bool Serialize(string key, ref ulong target)
			{
				AppendKey(key);
				AppendNumericValue(target);
				return true;
			}

			public bool Serialize(string key, ref ulong? target)
			{
				AppendKey(key);
				if (target.HasValue)
					AppendNumericValue(target.Value);
				else
					AppendNull();
				return true;
			}

			public bool Serialize(string key, ref float target)
			{
				AppendKey(key);
				AppendNumericValue(target);
				return true;
			}

			public bool Serialize(string key, ref float? target)
			{
				AppendKey(key);
				if (target.HasValue)
					AppendNumericValue(target.Value);
				else
					AppendNull();
				return true;
			}

			public bool Serialize(string key, ref double target)
			{
				AppendKey(key);
				AppendNumericValue(target);
				return true;
			}

			public bool Serialize(string key, ref double? target)
			{
				AppendKey(key);
				if (target.HasValue)
					AppendNumericValue(target.Value);
				else
					AppendNull();
				return true;
			}

			public bool Serialize(string key, ref string target)
			{
				AppendKey(key);
				AppendStringValue(target);
				return true;
			}

			public bool Serialize(string key, ref Guid target)
			{
				AppendKey(key);
				AppendStringValue(target.ToString());
				return true;
			}

			public bool Serialize(string key, ref StringBuilder target)
			{
				AppendKey(key);
				AppendStringValue(target);
				return true;
			}

			/// <summary>
			///
			/// </summary>
			/// <param name="key"></param>
			/// <param name="target"></param>
			/// <param name="formats">
			/// If multiple formats are given, the first format will be used.
			/// </param>
			/// <returns></returns>
			public bool Serialize(string key, ref DateTime target, params string[] formats)
			{
				//The "O" or "o" standard format specifier represents a custom date and
				//time format string using a pattern that preserves time zone information.
				string tmp = target.ToString(formats.Length > 0 ? formats[0] : "O");
				AppendKey(key);
				AppendStringValue(tmp);
				return true;
			}
#if BEAMABLE_ENABLE_UNITY_SERIALIZATION_TYPES
			public bool Serialize(string key, ref Rect target)
			{
				float[] data = new float[4];
				data[0] = target.xMin;
				data[1] = target.yMin;
				data[2] = target.width;
				data[3] = target.height;
				return SerializeArray(key, ref data);
			}

			public bool Serialize(string key, ref Vector2 target)
			{
				float[] data = new float[2];
				data[0] = target.x;
				data[1] = target.y;
				return SerializeArray(key, ref data);
			}
			public bool Serialize(string key, ref Vector3 target)
			{
				float[] data = new float[3];
				data[0] = target.x;
				data[1] = target.y;
				data[2] = target.z;
				return SerializeArray(key, ref data);
			}
			public bool Serialize(string key, ref Vector4 target)
			{
				float[] data = new float[4];
				data[0] = target.x;
				data[1] = target.y;
				data[2] = target.z;
				data[3] = target.w;
				return SerializeArray(key, ref data);
			}

			public bool Serialize(string key, ref Color target)
			{
				float[] data = new float[4];
				data[0] = target.r;
				data[1] = target.g;
				data[2] = target.b;
				data[3] = target.a;
				return SerializeArray(key, ref data);
			}
			public bool Serialize(string key, ref Quaternion target)
			{
				float[] data = new float[4];
				data[0] = target.x;
				data[1] = target.y;
				data[2] = target.z;
				data[3] = target.w;
				return SerializeArray(key, ref data);
			}
			public bool Serialize(string key, ref Gradient target)
			{
				// the same shape as SaveStream writes: two lists of numbers.
				// The first holds a time and an alpha for each alpha key, the second a time and
				// the red, green and blue of each color key.
				AppendKey(key);
				if (target == null)
				{
					AppendNull();
					return true;
				}

				var alphaKeys = target.alphaKeys;
				var colorKeys = target.colorKeys;

				StartArray();
				StartArray();
				for (int i = 0; alphaKeys != null && i < alphaKeys.Length; i++)
				{
					AppendNumericValue(alphaKeys[i].time);
					AppendNumericValue(alphaKeys[i].alpha);
				}
				EndArray();
				AppendSeperator();
				StartArray();
				for (int i = 0; colorKeys != null && i < colorKeys.Length; i++)
				{
					AppendNumericValue(colorKeys[i].time);
					AppendNumericValue(colorKeys[i].color.r);
					AppendNumericValue(colorKeys[i].color.g);
					AppendNumericValue(colorKeys[i].color.b);
				}
				EndArray();
				EndArray();
				AppendSeperator();
				return true;
			}
#endif

			public bool SerializeDictionary<TDict, T>(string key, ref TDict target) where TDict : IDictionary<string, T>, new()
			{
				AppendKey(key);
				if (target == null)
				{
					AppendNull();
				}
				else
				{
					StartObject();
					{
						var iter = target.GetEnumerator();

						var elemType = typeof(T) == typeof(object) ? null : typeof(T);


						while (iter.MoveNext())
						{
							var val = iter.Current;
							SerializeAny(val.Key, val.Value, elemType);
						}
					}
					EndObject();
					AppendSeperator();
				}

				return true;
			}

			public bool SerializeDictionary<T>(string key, ref Dictionary<string, T> target)
			{
				AppendKey(key);
				if (target == null)
				{
					AppendNull();
				}
				else
				{
					StartObject();
					{
						var iter = target.GetEnumerator();

						var elemType = typeof(T) == typeof(object) ? null : typeof(T);


						while (iter.MoveNext())
						{
							var val = iter.Current;
							SerializeAny(val.Key, val.Value, elemType);
						}
					}
					EndObject();
					AppendSeperator();
				}

				return true;
			}

			public bool SerializeInline<T>(string key, ref T value)
			   where T : ISerializable
			{
				return InternalSerialize<T>(key, value);
			}

			public bool Serialize<T>(string key, ref T value)
			   where T : ISerializable
			{
				return InternalSerialize<T>(key, value);
			}

			public bool SerializeList<TList>(string key, ref TList value)
			   where TList : IList, new()
			{
				return SerializeListInternal(key, value);
			}

			public bool SerializeKnownList<TElem>(string key, ref List<TElem> value) where TElem : ISerializable, new()
			{
				return SerializeListInternal2(key, value);
			}

			public bool SerializeILL<T>(string key, ref LinkedList<T> list) where T : ClassPool<T>, new()
			{
				return SerializeILLInternal<T>(key, ref list);
			}

			bool SerializeILLInternal<T>(string key, ref LinkedList<T> llist) where T : ClassPool<T>, new()
			{
				throw new NotSupportedException("LinkedList<T> llist Not Supported in Direct JSON Serialization");
			}

			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			private bool SerializeListInternal2<TElem>(string key, List<TElem> value)
				where TElem : ISerializable
			{
				AppendKey(key);
				if (value == null)
				{
					AppendNull();
					return true;
				}

				StartArray();
				{
					foreach (var t in value)
					{
						// TODO: CH: this isn't actually as fast as it could be.
						// The problem is that we need to rely on the dynamic dispatch to the sub object, which costs us like, .3ms from my Benchmarking.
						// I tried to create another variant where you passed in a MethodGroup/delegate, and it saved .3ms, but made for grosser code.
						InternalSerialize(null, t);
					}
				}
				EndArray();
				AppendSeperator();
				return true;
			}

			private bool SerializeListInternal<TList>(string key, TList value)
			   where TList : IList
			{
				AppendKey(key);
				if (value == null)
				{
					AppendNull();
					return true;
				}

				StartArray();
				{
					Type elemType = value.GetType().GetElementType();
					if (elemType == null)
						elemType = value.GetType().GetGenericArguments()[0];
					if (elemType == typeof(object))
						elemType = null;

					for (int i = 0; i < value.Count; i++)
					{
						SerializeAny(null, value[i], elemType);
					}
				}
				EndArray();
				AppendSeperator();
				return true;
			}

			public bool SerializeArray<T>(string key, ref T[] value)
			{
				return SerializeListInternal(key, value);
			}



			private void SerializeAny<T>(string key, T elem, Type elemType = null)
			{
				// We allow the caller to set the type, like for a list, otherwise we just take the generic arg
				if (elemType == null)
				{
					// explicitly handle null here, deferring boxing until it probably is already boxed
					if (elem == null)
					{
						AppendKey(key);
						AppendNull();
						return;
					}

					elemType = elem.GetType();
				}
				else if (elem == null)
				{
					// a null of any type, a nullable number in a list included.
					AppendKey(key);
					AppendNull();
					return;
				}
				else
				{
					// a nullable that holds a value is written as the value.
					elemType = Nullable.GetUnderlyingType(elemType) ?? elemType;
				}

				if (typeof(ISerializable).IsAssignableFrom(elemType))
				{
					InternalSerialize(key, (ISerializable)elem);
				}
				else if (typeof(IDictionary<string, object>).IsAssignableFrom(elemType))
				{
					var asTmp = elem as IDictionary<string, object>;
					Serialize(key, ref asTmp);
				}
				else if (typeof(IList).IsAssignableFrom(elemType))
				{
					SerializeListInternal(key, elem as IList);
				}
				// Most things can just pass to the generic, but add catchs for the specifics
				else if (typeof(string).IsAssignableFrom(elemType))
				{
					var asTmp = elem as string;
					Serialize(key, ref asTmp);
				}
				else if (typeof(StringBuilder).IsAssignableFrom(elemType))
				{
					var asTmp = elem as StringBuilder;
					Serialize(key, ref asTmp);
				}
				else
				{
					if (!elemType.IsValueType && EqualityComparer<T>.Default.Equals(elem, default(T)))
					{
						AppendKey(key);
						AppendNull();
					}
					else
					{
						AppendKey(key);
						// Numeric types need to be routed to the NumericValue functions, so that Stringbuilder doesn't allocate
						// Since ultimately they get cast anyway, just cast to the largest related data type;
						switch (Type.GetTypeCode(elemType))
						{
							case TypeCode.Byte:
							case TypeCode.UInt16:
							case TypeCode.UInt32:
							case TypeCode.UInt64:
								AppendNumericValue(Convert.ToUInt64(elem));
								break;
							case TypeCode.SByte:
							case TypeCode.Int16:
							case TypeCode.Int32:
							case TypeCode.Int64:
								AppendNumericValue(Convert.ToInt64(elem));
								break;
							case TypeCode.Decimal:
								// with every digit, and with a point whatever the culture of the thread is.
								_builder.Append(Convert.ToDecimal(elem).ToString(System.Globalization.CultureInfo.InvariantCulture));
								AppendSeperator();
								break;
							case TypeCode.Char:
								AppendStringValue(elem.ToString());
								break;
							case TypeCode.Single:
							case TypeCode.Double:
								AppendNumericValue(Convert.ToDouble(elem));
								break;
							case TypeCode.Boolean:
								AppendBooleanValue(Convert.ToBoolean(elem));
								break;
							case TypeCode.DateTime:
								var date = Convert.ToDateTime(elem);
								AppendStringValue(date.ToString("O"));
								break;
							default:
								if (elem is Guid || elem is TimeSpan || elem is DateTimeOffset)
								{
									// these have no text that is JSON as it is: they are written as strings.
									AppendStringValue(Convert.ToString(elem, System.Globalization.CultureInfo.InvariantCulture));
								}
								else
								{
									AppendValueUsingStringBuilder(elem);
								}
								break;
						}
					}
				}
			}

			private bool InternalSerialize<T>(string key, T value)
			   where T : ISerializable
			{
				AppendKey(key);
				if (value == null)
				{
					AppendNull();
				}
				else
				{
					StartObject();
					{
						value.Serialize(this);
					}
					EndObject();
					AppendSeperator();
				}

				return true;
			}


		}
	}
}
