namespace Beamable.Serialization.SmallerJSON.TypeModel
{
	/// <summary>
	/// Helpers for the names the compiler gives to fields.
	/// </summary>
	public static class FieldNaming
	{
		/// <summary>
		/// The compiler stores an auto-property "Name" in a field called "&lt;Name&gt;k__BackingField".
		/// Given the name of such a field, get the name of the property.
		///
		/// Any field name that starts with '&lt;' and has a '&gt;' is accepted, and the text between
		/// the two is returned.
		/// </summary>
		public static bool TryGetPropertyName(string fieldName, out string propertyName)
		{
			propertyName = null;
			if (string.IsNullOrEmpty(fieldName) || fieldName[0] != '<')
			{
				return false;
			}

			var end = fieldName.IndexOf('>', 1);
			if (end < 0)
			{
				return false;
			}

			propertyName = fieldName.Substring(1, end - 1);
			return true;
		}

		/// <summary>
		/// The name of the field the compiler makes for the auto-property <paramref name="propertyName"/>.
		/// </summary>
		public static string GetBackingFieldName(string propertyName)
		{
			return "<" + propertyName + ">k__BackingField";
		}
	}
}
