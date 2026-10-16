using System.Text;

namespace EveOPreview.Services.Implementation
{
	public sealed partial class LauncherLogParser
	{
		// ---- the "no longer running" list ----

		private void ResetGoneFilter()
		{
			this._goneInQuote = this._goneEscaped = this._goneWaitingForColon = this._goneSkippingValue = this._goneValueStarted = this._goneValueIsString = this._goneValueEscaped = false;
			this._goneQuoteChar = this._goneValueQuoteChar = '\0';
			this._goneValueDepth = 0;
			this._goneAfterMessage = -1;
			this._goneListOpen = -1;
			this._goneListScanner.Reset();
		}

		private void AppendToGone(LauncherLogResult result, char ch)
		{
			if (this._done) return;
			if (this._goneText.Length + 1 > LauncherLogParser.MaxGoneEventLength) { result.Skip(LauncherLogSkip.GoneTooLong); this._done = true; this._goneText.Clear(); this.ResetGoneFilter(); return; }
			this._goneText.Append(ch);
		}

		private void AppendToGone(LauncherLogResult result, string text)
		{
			if (this._done || string.IsNullOrEmpty(text)) return;
			if (this._goneText.Length + text.Length > LauncherLogParser.MaxGoneEventLength) { result.Skip(LauncherLogSkip.GoneTooLong); this._done = true; this._goneText.Clear(); this.ResetGoneFilter(); return; }
			this._goneText.Append(text);
		}

		private static bool IsKey(string line, int i, string key, out int colon)
		{
			colon = -1;
			int len = key.Length;
			if ((i + len > line.Length) || (string.CompareOrdinal(line, i, key, 0, len) != 0)) return false;
			if ((i + len < line.Length) && (char.IsLetterOrDigit(line[i + len]) || (line[i + len] == '_') || (line[i + len] == '$'))) return false;
			int k = i + len;
			while ((k < line.Length) && char.IsWhiteSpace(line[k])) k++;
			if (k < line.Length) { if (line[k] == ':') colon = k; return line[k] == ':'; }
			colon = line.Length;
			return true;
		}

		private void SkipGoneValue(char ch, LauncherLogResult result)
		{
			if (!this._goneValueStarted)
			{
				if (char.IsWhiteSpace(ch)) return;
				this._goneValueStarted = true;
				if (LauncherLogParser.IsQuote(ch)) { this._goneValueIsString = true; this._goneValueQuoteChar = ch; this._goneValueEscaped = false; }
				else if ((ch == '[') || (ch == '{')) { this._goneValueIsString = false; this._goneValueQuoteChar = '\0'; this._goneValueDepth = 1; this._goneValueEscaped = false; }
				else { this._goneValueIsString = false; this._goneValueDepth = 0; if ((ch == ',') || (ch == '}')) { this._goneSkippingValue = false; this.AppendToGone(result, ch); } }
				return;
			}
			if (this._goneValueIsString)
			{
				if (this._goneValueEscaped) this._goneValueEscaped = false;
				else if (ch == '\\') this._goneValueEscaped = true;
				else if (ch == this._goneValueQuoteChar) this._goneSkippingValue = false;
				return;
			}
			if (this._goneValueDepth > 0)
			{
				if (this._goneValueQuoteChar != '\0')
				{
					if (this._goneValueEscaped) this._goneValueEscaped = false;
					else if (ch == '\\') this._goneValueEscaped = true;
					else if (ch == this._goneValueQuoteChar) this._goneValueQuoteChar = '\0';
					return;
				}
				if (LauncherLogParser.IsQuote(ch)) { this._goneValueQuoteChar = ch; this._goneValueEscaped = false; }
				else if ((ch == '[') || (ch == '{')) this._goneValueDepth++;
				else if (((ch == ']') || (ch == '}')) && (--this._goneValueDepth == 0)) this._goneSkippingValue = false;
				return;
			}
			if ((ch == ',') || (ch == '}')) { this._goneSkippingValue = false; this.AppendToGone(result, ch); }
		}

		private void AppendGoneLine(string line, LauncherLogResult result)
		{
			if (this._done || (line == null)) return;
			for (int i = 0; i < line.Length; i++)
			{
				if (this._done) return;
				char ch = line[i];
				if (this._goneSkippingValue) { this.SkipGoneValue(ch, result); continue; }
				if (this._goneWaitingForColon)
				{
					if (char.IsWhiteSpace(ch)) { this.AppendToGone(result, ch); continue; }
					if (ch == ':') { this.AppendToGone(result, ": []"); this._goneWaitingForColon = false; this._goneSkippingValue = true; this._goneValueStarted = false; continue; }
					this._goneWaitingForColon = false;
					this.AppendToGone(result, ch);
					continue;
				}
				if (this._goneInQuote)
				{
					if (this._goneEscaped) this._goneEscaped = false;
					else if (ch == '\\') this._goneEscaped = true;
					else if (ch == this._goneQuoteChar) { this._goneInQuote = false; this._goneQuoteChar = '\0'; }
					this.AppendToGone(result, ch);
					continue;
				}
				if (LauncherLogParser.IsQuote(ch))
				{
					if (LauncherLogParser.IsKey(line, i + 1, "commandLine" + ch, out int colon))
					{
						if (colon < line.Length) { this.AppendToGone(result, line.Substring(i, colon - i + 1) + " []"); this._goneSkippingValue = true; this._goneValueStarted = false; i = colon; continue; }
						this.AppendToGone(result, line.Substring(i)); this._goneWaitingForColon = true; break;
					}
					this._goneInQuote = true; this._goneQuoteChar = ch; this._goneEscaped = false;
					this.AppendToGone(result, ch);
					continue;
				}
				if ((ch == 'c') && ((i == 0) || (!char.IsLetterOrDigit(line[i - 1]) && (line[i - 1] != '_') && (line[i - 1] != '$'))))
				{
					if (LauncherLogParser.IsKey(line, i, "commandLine", out int colon))
					{
						if (colon < line.Length) { this.AppendToGone(result, line.Substring(i, colon - i + 1) + " []"); this._goneSkippingValue = true; this._goneValueStarted = false; i = colon; continue; }
						this.AppendToGone(result, line.Substring(i)); this._goneWaitingForColon = true; break;
					}
				}
				this.AppendToGone(result, ch);
			}
		}

		private void TryFinishGone(LauncherLogResult result)
		{
			if (this._done)
			{
				return;
			}

			if (this._goneListOpen < 0)
			{
				string textSoFar = this._goneText.ToString();
				if (this._goneAfterMessage < 0)
				{
					if (!LauncherLogLayout.TryFindGoneMessage(textSoFar, out this._goneAfterMessage))
					{
						return;
					}
				}

				int open = LauncherLogLayout.FindListStart(textSoFar, this._goneAfterMessage);
				if (open < 0)
				{
					return;
				}

				this._goneListOpen = open;
				this._goneListScanner.Open = open;
				this._goneListScanner.ScanIndex = open;
			}

			int close = this._goneListScanner.Scan(this._goneText);
			if (close < 0)
			{
				return;
			}

			string text = this._goneText.ToString();
			this.CollectedGoneTextHook?.Invoke(text);

			int openIndex = this._goneListOpen;
			this._done = true;
			this._goneText.Clear();
			this.ResetGoneFilter();
			LauncherLogParser.ReadGoneList(text, openIndex, close, result);
		}
	}
}
