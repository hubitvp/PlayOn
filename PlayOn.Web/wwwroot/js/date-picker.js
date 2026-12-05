document.querySelectorAll('[data-date-picker]').forEach(input => {
    const picker = window.flatpickr(input, {
        dateFormat: 'Y-m-d',
        altInput: true,
        altFormat: 'd/m/Y'
    });

    const buttonSelector = input.dataset.datePickerButton;
    if (!buttonSelector) return;

    const button = document.querySelector(buttonSelector);
    if (!button) return;

    button.classList.remove('d-none');
    button.addEventListener('click', () => picker.open());
});
