using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// An SVG path's d attribute added to a GraphicsPath: the commands M, L, H, V, C, A and Z, absolute and relative (the icon sources use
	/// the absolute ones). An arc is turned into cubic Béziers as the SVG specification's implementation notes (F.6) describe
	/// </summary>
	internal static class SvgPathData
	{
		public static void Add(GraphicsPath path, string data)
		{
			List<string> tokens = SvgPathData.Tokens(data);
			int at = 0;
			char command = 'M';
			PointF current = PointF.Empty;
			PointF start = PointF.Empty;
			while (at < tokens.Count)
			{
				if (char.IsLetter(tokens[at][0]))
				{
					command = tokens[at][0];
					at++;
					if (command == 'Z' || command == 'z')
					{
						path.CloseFigure();
						current = start;
						continue;
					}
				}

				bool relative = char.IsLower(command);
				float dx = relative ? current.X : 0f;
				float dy = relative ? current.Y : 0f;
				float Next() => float.Parse(tokens[at++], NumberStyles.Float, CultureInfo.InvariantCulture);
				switch (char.ToUpperInvariant(command))
				{
					case 'M':
						path.StartFigure();
						current = new PointF(Next() + dx, Next() + dy);
						start = current;
						// Pairs after a move are lines
						command = relative ? 'l' : 'L';
						break;
					case 'L':
					{
						PointF to = new PointF(Next() + dx, Next() + dy);
						path.AddLine(current, to);
						current = to;
						break;
					}

					case 'H':
					{
						PointF to = new PointF(Next() + dx, current.Y);
						path.AddLine(current, to);
						current = to;
						break;
					}

					case 'V':
					{
						PointF to = new PointF(current.X, Next() + dy);
						path.AddLine(current, to);
						current = to;
						break;
					}

					case 'C':
					{
						PointF c1 = new PointF(Next() + dx, Next() + dy);
						PointF c2 = new PointF(Next() + dx, Next() + dy);
						PointF to = new PointF(Next() + dx, Next() + dy);
						path.AddBezier(current, c1, c2, to);
						current = to;
						break;
					}

					case 'A':
					{
						float rx = Next();
						float ry = Next();
						float rotation = Next();
						bool large = Next() != 0f;
						bool sweep = Next() != 0f;
						PointF to = new PointF(Next() + dx, Next() + dy);
						SvgPathData.AddArc(path, current, to, rx, ry, rotation, large, sweep);
						current = to;
						break;
					}

					default:
						throw new FormatException($"path command {command} is not used by the icon sources");
				}
			}
		}

		private static List<string> Tokens(string data)
		{
			List<string> tokens = new List<string>();
			int i = 0;
			while (i < data.Length)
			{
				char c = data[i];
				if (char.IsWhiteSpace(c) || c == ',')
				{
					i++;
				}
				else if (char.IsLetter(c) && c != 'e' && c != 'E')
				{
					tokens.Add(c.ToString());
					i++;
				}
				else
				{
					int begin = i;
					i++;
					while (i < data.Length && (char.IsDigit(data[i]) || data[i] == '.' || data[i] == 'e' || data[i] == 'E' || ((data[i] == '-' || data[i] == '+') && (data[i - 1] == 'e' || data[i - 1] == 'E'))))
					{
						i++;
					}

					tokens.Add(data.Substring(begin, i - begin));
				}
			}

			return tokens;
		}

		// The endpoint arc to its centre form, then one cubic Bézier per quarter turn or less (SVG 1.1 F.6.5 and F.6.6)
		private static void AddArc(GraphicsPath path, PointF from, PointF to, float rx, float ry, float rotationDegrees, bool large, bool sweep)
		{
			if (rx == 0f || ry == 0f || from == to)
			{
				path.AddLine(from, to);
				return;
			}

			double phi = rotationDegrees * Math.PI / 180.0;
			double cos = Math.Cos(phi);
			double sin = Math.Sin(phi);
			double hx = (from.X - to.X) / 2.0;
			double hy = (from.Y - to.Y) / 2.0;
			double x1 = (cos * hx) + (sin * hy);
			double y1 = (-sin * hx) + (cos * hy);
			double a = Math.Abs(rx);
			double b = Math.Abs(ry);
			double lambda = ((x1 * x1) / (a * a)) + ((y1 * y1) / (b * b));
			if (lambda > 1.0)
			{
				a *= Math.Sqrt(lambda);
				b *= Math.Sqrt(lambda);
			}

			double numerator = (a * a * b * b) - (a * a * y1 * y1) - (b * b * x1 * x1);
			double denominator = (a * a * y1 * y1) + (b * b * x1 * x1);
			double factor = Math.Sqrt(Math.Max(0.0, numerator / denominator)) * (large == sweep ? -1.0 : 1.0);
			double cx1 = factor * a * y1 / b;
			double cy1 = -factor * b * x1 / a;
			double cx = (cos * cx1) - (sin * cy1) + ((from.X + to.X) / 2.0);
			double cy = (sin * cx1) + (cos * cy1) + ((from.Y + to.Y) / 2.0);
			double theta = Angle(1, 0, (x1 - cx1) / a, (y1 - cy1) / b);
			double delta = Angle((x1 - cx1) / a, (y1 - cy1) / b, (-x1 - cx1) / a, (-y1 - cy1) / b);
			if (!sweep && delta > 0)
			{
				delta -= 2 * Math.PI;
			}
			else if (sweep && delta < 0)
			{
				delta += 2 * Math.PI;
			}

			int segments = Math.Max(1, (int)Math.Ceiling(Math.Abs(delta) / (Math.PI / 2) - 1e-9));
			double step = delta / segments;
			double k = 4.0 / 3.0 * Math.Tan(step / 4.0);
			PointF On(double t) => new PointF((float)(cx + (a * Math.Cos(t) * cos) - (b * Math.Sin(t) * sin)), (float)(cy + (a * Math.Cos(t) * sin) + (b * Math.Sin(t) * cos)));
			PointF Derivative(double t) => new PointF((float)((-a * Math.Sin(t) * cos) - (b * Math.Cos(t) * sin)), (float)((-a * Math.Sin(t) * sin) + (b * Math.Cos(t) * cos)));
			PointF last = from;
			for (int i = 0; i < segments; i++)
			{
				double t0 = theta + (i * step);
				double t1 = t0 + step;
				PointF end = i == segments - 1 ? to : On(t1);
				PointF d0 = Derivative(t0);
				PointF d1 = Derivative(t1);
				PointF c1 = new PointF(last.X + (float)(k * d0.X), last.Y + (float)(k * d0.Y));
				PointF c2 = new PointF(end.X - (float)(k * d1.X), end.Y - (float)(k * d1.Y));
				path.AddBezier(last, c1, c2, end);
				last = end;
			}
		}

		private static double Angle(double ux, double uy, double vx, double vy)
		{
			return Math.Atan2((ux * vy) - (uy * vx), (ux * vx) + (uy * vy));
		}
	}
}
