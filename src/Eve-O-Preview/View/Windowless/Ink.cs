using System;
using System.Drawing;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A colour the engine draws: a palette token, or one of the palette's state colours (Palette.States.cs: a hover, pressed or focus look
	/// 00-shared draws, its dark and its light value). Both live in the palette (README section 6: a colour change is an edit of the palette
	/// only); a token converts to an ink by itself, so every paint call takes either
	/// </summary>
	public readonly struct Ink : IEquatable<Ink>
	{
		private readonly Color _dark;
		private readonly Color _light;

		private Ink(Token? token, Color dark, Color light)
		{
			this.Token = token;
			this._dark = dark;
			this._light = light;
		}

		/// <summary>The token, when the ink is one (null: a state colour).</summary>
		public Token? Token { get; }

		public static implicit operator Ink(Token token) => new Ink(token, Color.Empty, Color.Empty);

		/// <summary>
		/// A state colour of the palette (Palette.States.cs): its dark and its light value; also a colour the engine computes from the palette's
		/// (a faded border), so it takes the palette's kept brush (PaintContext.RingDevice)
		/// </summary>
		internal static Ink State(Color dark, Color light) => new Ink(null, dark, light);

		/// <summary>The ink's colour in a palette's theme.</summary>
		public Color In(Palette palette) => this.Token.HasValue ? palette[this.Token.Value] : palette.Theme == Theme.Dark ? this._dark : this._light;

		public bool Equals(Ink other) => this.Token == other.Token && this._dark == other._dark && this._light == other._light;

		public override bool Equals(object obj) => obj is Ink other && this.Equals(other);

		public override int GetHashCode() => HashCode.Combine(this.Token, this._dark, this._light);

		public static bool operator ==(Ink a, Ink b) => a.Equals(b);

		public static bool operator !=(Ink a, Ink b) => !a.Equals(b);

		public override string ToString() => this.Token.HasValue ? this.Token.Value.ToString() : $"State({this._dark.R},{this._dark.G},{this._dark.B} / {this._light.R},{this._light.G},{this._light.B})";
	}
}
