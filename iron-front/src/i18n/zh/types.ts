/** An event in Chinese: title, description, and for each choice its label and tooltip. */
export interface EventZh {
  t: string;
  d: string;
  o: [string, string][];
}

/** A catalog entry in Chinese: name and description (and for a technology, what it grants). */
export interface EntryZh {
  n: string;
  d?: string;
  g?: string;
}
