window.blurElement = (element) => {
    if (element instanceof HTMLElement) {
        element.blur();
    }
}; 