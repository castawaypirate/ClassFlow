window.blurElement = (element) => {
    if (element instanceof HTMLElement) {
        element.blur();
    }
}; 

window._escListener = null;
window.addEscListener = function(dotNetHelper) {
    window.removeEscListener();
    window._escListener = function(e) {
        if (e.key === 'Escape') {
            dotNetHelper.invokeMethodAsync('OnEscPressed');
        }
    };
    window.addEventListener('keydown', window._escListener);
};

window.removeEscListener = function() {
    if (window._escListener) {
        window.removeEventListener('keydown', window._escListener);
        window._escListener = null;
    }
}; 