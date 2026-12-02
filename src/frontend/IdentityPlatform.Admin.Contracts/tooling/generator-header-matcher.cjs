const { Minimatch, braceExpand, minimatch: matchHeaderGlob } = require("minimatch");

// Redocly header rules use only the destinations in the bounded expansion.
// The pinned native matcher handles top-level negation before invoking this hook.
class HeaderDestinationMatcher extends Minimatch {
    braceExpand() {
        return braceExpand(this.pattern);
    }

    // Each row already describes one admitted alternative. Avoid constructing
    // the optional prefix and suffix indexes used to merge them for glob walks.
    mergeRows() {}
}

function minimatch(url, pattern) {
    if (!pattern.includes("{")) return matchHeaderGlob(url, pattern);
    // Skip native compact ranges and compile the concrete alternatives above.
    return new HeaderDestinationMatcher(pattern, { nobrace: true }).match(url);
}
